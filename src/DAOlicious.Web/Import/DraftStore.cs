using System.Text.Json;
using System.Text.Json.Nodes;

namespace DAOlicious.Web.Import;

/// <summary>
/// A recipe draft read from a photo, PDF, text or social post (ADR 0011). The person
/// checks and corrects it before it is rated and stored by the ingest.
/// </summary>
public sealed record RecipeDraft(
    string Title,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    IReadOnlyList<string> Uncertain,
    string SourceKind,
    string? SourceUrl,
    bool Blank = false,
    RecipeNumbers? Numbers = null,
    string? TranslatedFrom = null,
    string? UnitOrigin = null)
{
    /// <summary>The reading is certain, so nobody has to check it (<c>draft_trust.py</c>, ADR 0095).</summary>
    public bool Sure { get; init; }

    /// <summary>Indexes of the ingredient lines that could not be confirmed.</summary>
    public IReadOnlyList<int> Doubts { get; init; } = [];

    /// <summary>Lines of the source that may be ingredients the draft does not have.</summary>
    public IReadOnlyList<string> LeftOut { get; init; } = [];

    /// <summary>More than single lines needs a look (cut off, handwritten, servings unknown): the check page shows everything.</summary>
    public bool WholeUnclear { get; init; }

    /// <summary>The recipe id a post is stored under; null for everything that is always a new recipe.</summary>
    public string? StoredAs { get; init; }
}

/// <summary>
/// A stored recipe as changed on the edit page. Saved as a draft with the recipe id, so the
/// ingest rates it again and replaces the row (origin <c>edited</c>, ADR 0011/0012).
/// </summary>
public sealed record RecipeEdit(
    string RecipeId,
    string Title,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    int? PrepTimeMinutes,
    int? CookTimeMinutes,
    int? RestTimeMinutes,
    int? TotalTimeMinutes,
    string? SourceUrl,
    int? Servings = null);

/// <summary>An uploaded file for a draft: original name, declared type and content.</summary>
public sealed record DraftFile(string FileName, string? ContentType, Stream Content);

/// <summary>
/// Folders under <c>import-drafts/</c> next to the database, one per draft:
/// <c>input/</c> (uploads, deleted once read), <c>text.txt</c>, <c>url.txt</c> and the
/// <c>draft.json</c> written by <c>extract_draft</c>. Only plain files, no logic: reading
/// and rating happen in the Python ingest.
/// </summary>
public sealed partial class DraftStore(string root, TimeProvider time)
{
    /// <summary>Drafts older than this are removed: when a new one is created and by <see cref="DraftCleanup"/>.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(3);

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Folder that holds all drafts.</summary>
    public string Root { get; } = root;

    /// <summary>Creates a draft folder from the inputs and returns its id.</summary>
    public async Task<string> CreateAsync(
        IReadOnlyList<DraftFile> files, string? text, string? url, CancellationToken ct, string? kind = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        RemoveExpired();

        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        if (kind is not null)
        {
            // First: the kind decides how long the folder is kept, also when an upload breaks off.
            await File.WriteAllTextAsync(Path.Combine(dir, "kind.txt"), kind, ct).ConfigureAwait(false);
        }

        await SaveInputsAsync(dir, files, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(text))
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "text.txt"), text.Trim(), ct).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(url))
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "url.txt"), url.Trim(), ct).ConfigureAwait(false);
        }

        return id;
    }

    private static async Task SaveInputsAsync(string dir, IReadOnlyList<DraftFile> files, CancellationToken ct)
    {
        if (files.Count == 0)
        {
            return;
        }

        var input = Directory.CreateDirectory(Path.Combine(dir, "input")).FullName;
        for (var i = 0; i < files.Count; i++)
        {
            // Own file names (index + known extension): nothing from the upload reaches the path.
            var target = Path.Combine(input, $"{i + 1:D2}{SafeExtension(files[i])}");
#pragma warning disable CA3003 // SafeExtension returns only its own fixed endings; the analyzer does not follow it here
            var stream = File.Create(target);
#pragma warning restore CA3003
            await using (stream.ConfigureAwait(false))
            {
                await files[i].Content.CopyToAsync(stream, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Writes an edited recipe as a ready draft (no reading step) and returns its id.
    /// The draft carries the recipe id, so saving it replaces the stored recipe.
    /// </summary>
    public string CreateEdit(RecipeEdit edit) => CreateReady(edit, "edited");

    /// <summary>
    /// Writes the edit of a recipe from elsewhere as a ready draft for the household's own version
    /// (docs/features/our-version.md): saving it rates our version and keeps the original.
    /// </summary>
    public string CreateOwnVersion(RecipeEdit edit) => CreateReady(edit, OwnVersionKind);

    /// <summary>The draft's <c>source_kind</c> for our version (<c>import_draft</c> hands it to <c>own_version</c>).</summary>
    public const string OwnVersionKind = "own";

    /// <summary>
    /// Writes an own recipe from the export ZIP as a ready draft under its old id and returns
    /// the draft id. Saving it stores the recipe again (origin <c>text</c>), rated anew.
    /// </summary>
    public string CreateRestored(RecipeEdit recipe) => CreateReady(recipe, "text");

    private string CreateReady(RecipeEdit edit, string sourceKind)
    {
        ArgumentNullException.ThrowIfNull(edit);
        RemoveExpired();

        var id = Guid.NewGuid().ToString("N");
        _ = Directory.CreateDirectory(FolderOf(id));
        var json = new JsonObject
        {
            ["id"] = edit.RecipeId,
            ["title"] = edit.Title.Trim(),
            ["ingredients"] = ToArray(edit.Ingredients),
            ["instructions"] = ToArray(edit.Instructions),
            ["prep_time_minutes"] = edit.PrepTimeMinutes,
            ["cook_time_minutes"] = edit.CookTimeMinutes,
            ["rest_time_minutes"] = edit.RestTimeMinutes,
            ["total_time_minutes"] = edit.TotalTimeMinutes,
            ["servings"] = edit.Servings,
            ["source_kind"] = sourceKind,
            ["source_url"] = edit.SourceUrl is { } url && url.StartsWith("http", StringComparison.Ordinal) ? url : null,
        };
        _ = WriteDraftJson(id, json);
        return id;
    }

    /// <summary>
    /// Writes an empty, ready draft for a recipe the person writes down themselves (no
    /// reading step, no Claude) and returns its id. Saving it stores a new recipe
    /// (<c>eigen-&lt;id&gt;</c>, origin <c>text</c>, no source).
    /// </summary>
    public string CreateBlank()
    {
        RemoveExpired();

        var id = Guid.NewGuid().ToString("N");
        _ = Directory.CreateDirectory(FolderOf(id));
        var json = new JsonObject
        {
            ["title"] = string.Empty,
            ["ingredients"] = new JsonArray(),
            ["instructions"] = new JsonArray(),
            ["source_kind"] = "text",
            ["blank"] = true,
        };
        _ = WriteDraftJson(id, json);
        return id;
    }

    /// <summary>True for ids this store creates (32 hex characters).</summary>
    public static bool IsValidId(string? id) =>
        id is { Length: 32 } && id.All(char.IsAsciiHexDigitLower);

    /// <summary>Folder of a draft (the id is validated, so it cannot leave the root).</summary>
    public string FolderOf(string id) =>
        IsValidId(id) ? Path.Combine(Root, id) : throw new ArgumentException("Invalid draft id.", nameof(id));

    /// <summary>Path of the draft JSON written by the ingest.</summary>
    public string DraftFileOf(string id) => Path.Combine(FolderOf(id), "draft.json");

    /// <summary>Reads the draft, or null when there is none (yet).</summary>
    public RecipeDraft? Read(string id)
    {
        var json = ReadDraftJson(id);
        return json is null
            ? null
            : new RecipeDraft(
                (string?)json["title"] ?? string.Empty,
                Lines(json["ingredients"]),
                Lines(json["instructions"]),
                Lines(json["uncertain"]),
                (string?)json["source_kind"] ?? "text",
                (string?)json["source_url"],
                (bool?)json["blank"] ?? false,
                new RecipeNumbers(
                    (int?)json["prep_time_minutes"], (int?)json["cook_time_minutes"],
                    (int?)json["total_time_minutes"], (int?)json["servings"]),
                (string?)json["translated_from"],
                // Only with the source's own lines can the measures be converted again (draft_units).
                Lines(json["source_ingredients"]).Count > 0 ? (string?)json["unit_origin"] : null)
            {
                Sure = (bool?)json["sure"] ?? false,
                Doubts = [.. (json["doubts"] as JsonArray ?? []).Select(static i => (int?)i ?? -1)],
                LeftOut = Lines(json["left_out"]),
                WholeUnclear = (bool?)json["whole_unclear"] ?? false,
                StoredAs = (string?)json["stored_as"],
            };
    }

    /// <summary>
    /// Stores the corrected title, ingredients and steps and, when given, the corrected times
    /// and servings; keeps all other fields the ingest wrote (rest time, source, image).
    /// False when the draft is gone.
    /// </summary>
    public bool SaveCorrections(
        string id, string title, IEnumerable<string> ingredients, IEnumerable<string> instructions,
        RecipeNumbers? numbers = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (ReadDraftJson(id) is not { } json)
        {
            return false;
        }

        json["title"] = title.Trim();
        json["ingredients"] = ToArray(ingredients);
        json["instructions"] = ToArray(instructions);
        if (numbers is not null)
        {
            json["prep_time_minutes"] = numbers.PrepTimeMinutes;
            json["cook_time_minutes"] = numbers.CookTimeMinutes;
            json["total_time_minutes"] = numbers.TotalTimeMinutes;
            json["servings"] = numbers.Servings;
        }

        return WriteDraftJson(id, json) && Touch(id);
    }

    /// <summary>
    /// Measuring conventions a read draft can be converted with again (keys of
    /// <c>draft_units.CONVENTIONS</c>): US and India (same cup), UK, Australia/New Zealand/Canada, Japan.
    /// </summary>
    public static readonly IReadOnlyList<string> UnitOrigins = ["us", "uk", "au", "jp"];

    private const string UnitsFile = "units.txt";

    /// <summary>
    /// Asks the reading job to convert the draft's measures again with <paramref name="origin"/>
    /// (<c>units.txt</c>); false for an unknown convention or when the draft is gone.
    /// </summary>
    public bool RequestUnits(string id, string? origin)
    {
        return origin is not null && UnitOrigins.Contains(origin)
            && WriteWhole(Path.Combine(FolderOf(id), UnitsFile), origin);
    }

    /// <summary>Stores the link the person gave as the source (null = none); only for photo and text drafts.</summary>
    public void SaveSourceUrl(string id, string? url)
    {
        if (ReadDraftJson(id) is { } json)
        {
            json["source_url"] = url;
            _ = WriteDraftJson(id, json);
        }
    }

    /// <summary>The Instagram/TikTok link the draft was started with, if any.</summary>
    public string? LinkOf(string id)
    {
        var path = IsValidId(id) ? Path.Combine(FolderOf(id), "url.txt") : null;
        return path is null ? null : ReadText(path)?.Trim();
    }

    /// <summary>Deletes the uploaded files once the draft exists (saves volume space).</summary>
    public void DeleteInputs(string id)
    {
        var input = Path.Combine(FolderOf(id), "input");
        if (Directory.Exists(input))
        {
            Directory.Delete(input, recursive: true);
        }
    }

    /// <summary>Deletes a draft completely.</summary>
    public void Delete(string id)
    {
        if (IsValidId(id) && Directory.Exists(FolderOf(id)))
        {
            DeleteFolder(FolderOf(id));
        }
    }

    /// <summary>Deletes drafts past <see cref="Lifetime"/>, scanned photos past <see cref="ScanLifetime"/> and words about a person past <see cref="PersonLifetime"/>.</summary>
    public void RemoveExpired()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var id = Path.GetFileName(dir);
            if (id.EndsWith(GoneSuffix, StringComparison.Ordinal)
                || (IsValidId(id) && Directory.GetLastWriteTimeUtc(dir) < now - LifetimeOf(ReadLine(id, "kind.txt"))))
            {
                DeleteFolder(dir);
            }
        }
    }

    private static TimeSpan LifetimeOf(string? kind) => kind switch
    {
        ScanMark or StockMark => ScanLifetime,
        PersonKind => PersonLifetime,
        _ => Lifetime,
    };

    /// <summary>True for the file types the ingest can read (photos and PDFs).</summary>
    public static bool IsSupported(DraftFile file) =>
        file is not null && SafeExtension(file) != ".bin";

    private static string SafeExtension(DraftFile file) =>
        file.ContentType?.ToUpperInvariant() switch
        {
            "IMAGE/JPEG" => ".jpg",
            "IMAGE/PNG" => ".png",
            "IMAGE/WEBP" => ".webp",
            "IMAGE/GIF" => ".gif",
            "IMAGE/HEIC" or "IMAGE/HEIF" => ".heic",
            "APPLICATION/PDF" => ".pdf",
            _ => ExtensionOf(file.FileName),
        };

    private static string ExtensionOf(string fileName) =>
        Path.GetExtension(fileName).ToUpperInvariant() switch
        {
            ".JPG" or ".JPEG" => ".jpg",
            ".PNG" => ".png",
            ".WEBP" => ".webp",
            ".GIF" => ".gif",
            ".HEIC" or ".HEIF" => ".heic",
            ".PDF" => ".pdf",
            _ => ".bin",
        };

    private static List<string> Lines(JsonNode? node) =>
        node is JsonArray array
            ? [.. array.Select(n => n?.ToString().Trim() ?? string.Empty).Where(s => s.Length > 0)]
            : [];

    private static JsonArray ToArray(IEnumerable<string> lines) =>
        [.. lines.Select(l => l.Trim()).Where(l => l.Length > 0).Select(l => (JsonNode?)JsonValue.Create(l))];
}
