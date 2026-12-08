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
    RecipeNumbers? Numbers = null);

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

/// <summary>
/// A draft that is ready to check but not saved yet, for the list on the import page.
/// <paramref name="KeptUntil"/> is when the store removes it (see <see cref="DraftStore.Lifetime"/>).
/// </summary>
public sealed record OpenDraft(string Id, string Title, string SourceKind, DateTimeOffset KeptUntil);

/// <summary>An uploaded file for a draft: original name, declared type and content.</summary>
public sealed record DraftFile(string FileName, string? ContentType, Stream Content);

/// <summary>
/// Folders under <c>import-drafts/</c> next to the database, one per draft:
/// <c>input/</c> (uploads, deleted once read), <c>text.txt</c>, <c>url.txt</c> and the
/// <c>draft.json</c> written by <c>extract_draft</c>. Only plain files, no logic: reading
/// and rating happen in the Python ingest.
/// </summary>
public sealed class DraftStore(string root, TimeProvider time)
{
    /// <summary>Drafts older than this are removed when a new one is created.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(3);

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Folder that holds all drafts.</summary>
    public string Root { get; } = root;

    /// <summary>Creates a draft folder from the inputs and returns its id.</summary>
    public async Task<string> CreateAsync(
        IReadOnlyList<DraftFile> files, string? text, string? url, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(files);
        PruneOld();

        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        if (files.Count > 0)
        {
            var input = Directory.CreateDirectory(Path.Combine(dir, "input")).FullName;
            for (var i = 0; i < files.Count; i++)
            {
                // Own file names (index + known extension): nothing from the upload reaches the path.
                var target = Path.Combine(input, $"{i + 1:D2}{SafeExtension(files[i])}");
                var stream = File.Create(target);
                await using (stream.ConfigureAwait(false))
                {
                    await files[i].Content.CopyToAsync(stream, ct).ConfigureAwait(false);
                }
            }
        }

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

    /// <summary>
    /// Writes an edited recipe as a ready draft (no reading step) and returns its id.
    /// The draft carries the recipe id, so saving it replaces the stored recipe.
    /// </summary>
    public string CreateEdit(RecipeEdit edit) => CreateReady(edit, "edited");

    /// <summary>
    /// Writes an own recipe from the export ZIP as a ready draft under its old id and returns
    /// the draft id. Saving it stores the recipe again (origin <c>text</c>), rated anew.
    /// </summary>
    public string CreateRestored(RecipeEdit recipe) => CreateReady(recipe, "text");

    private string CreateReady(RecipeEdit edit, string sourceKind)
    {
        ArgumentNullException.ThrowIfNull(edit);
        PruneOld();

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
        File.WriteAllText(DraftFileOf(id), json.ToJsonString(Indented));
        return id;
    }

    /// <summary>
    /// Writes an empty, ready draft for a recipe the person writes down themselves (no
    /// reading step, no Claude) and returns its id. Saving it stores a new recipe
    /// (<c>eigen-&lt;id&gt;</c>, origin <c>text</c>, no source).
    /// </summary>
    public string CreateBlank()
    {
        PruneOld();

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
        File.WriteAllText(DraftFileOf(id), json.ToJsonString(Indented));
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
        if (!IsValidId(id) || !File.Exists(DraftFileOf(id)))
        {
            return null;
        }

        var json = JsonNode.Parse(File.ReadAllText(DraftFileOf(id)))?.AsObject();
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
                    (int?)json["total_time_minutes"], (int?)json["servings"]));
    }

    /// <summary>
    /// Stores the corrected title, ingredients and steps and, when given, the corrected times
    /// and servings; keeps all other fields the ingest wrote (rest time, source, image).
    /// </summary>
    public void SaveCorrections(
        string id, string title, IEnumerable<string> ingredients, IEnumerable<string> instructions,
        RecipeNumbers? numbers = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        var path = DraftFileOf(id);
        var json = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? [];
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

        File.WriteAllText(path, json.ToJsonString(Indented));
    }

    /// <summary>The Instagram/TikTok link the draft was started with, if any.</summary>
    public string? LinkOf(string id)
    {
        var path = IsValidId(id) ? Path.Combine(FolderOf(id), "url.txt") : null;
        return path is not null && File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }

    /// <summary>
    /// Drafts the person can still continue, newest first: read (or started by hand and
    /// typed into), not saved yet and not edits or restores of stored recipes (those carry
    /// a recipe id and are saved right away). Untouched empty own-recipe drafts are left out.
    /// </summary>
    public IReadOnlyList<OpenDraft> Open()
    {
        if (!Directory.Exists(Root))
        {
            return [];
        }

        var now = time.GetUtcNow();
        var open = new List<OpenDraft>();
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var id = Path.GetFileName(dir);
            if (!IsValidId(id) || File.Exists(SavedMarkerOf(id)) || ReadOpen(id) is not { } draft)
            {
                continue;
            }

            var keptUntil = new DateTimeOffset(Directory.GetLastWriteTimeUtc(dir), TimeSpan.Zero) + Lifetime;
            if (keptUntil > now)
            {
                open.Add(draft with { KeptUntil = keptUntil });
            }
        }

        return [.. open.OrderByDescending(static d => d.KeptUntil)];
    }

    /// <summary>
    /// Notes that the draft was saved as a recipe, so it no longer shows as open. The draft
    /// itself stays until it expires (the status page can still lead back to it).
    /// </summary>
    public void MarkSaved(string id)
    {
        if (IsValidId(id) && Directory.Exists(FolderOf(id)))
        {
            File.WriteAllText(SavedMarkerOf(id), string.Empty);
        }
    }

    private string SavedMarkerOf(string id) => Path.Combine(FolderOf(id), "saved");

    private OpenDraft? ReadOpen(string id)
    {
        if (!File.Exists(DraftFileOf(id)))
        {
            return null;
        }

        JsonObject? json;
        try
        {
            json = JsonNode.Parse(File.ReadAllText(DraftFileOf(id)))?.AsObject();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException)
        {
            return null;
        }

        if (json is null || json["id"] is not null)
        {
            return null;
        }

        var title = ((string?)json["title"])?.Trim() ?? string.Empty;
        return title.Length == 0 && Lines(json["ingredients"]).Count == 0
            ? null
            : new OpenDraft(id, title, (string?)json["source_kind"] ?? "text", default);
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
            Directory.Delete(FolderOf(id), recursive: true);
        }
    }

    private void PruneOld()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        var cutoff = time.GetUtcNow().UtcDateTime - Lifetime;
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            if (IsValidId(Path.GetFileName(dir)) && Directory.GetLastWriteTimeUtc(dir) < cutoff)
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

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
