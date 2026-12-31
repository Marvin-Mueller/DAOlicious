using System.Text.Json;
using System.Text.Json.Nodes;

namespace DAOlicious.Web.Import;

/// <summary>
/// A draft that is ready to check but not saved yet, for the list on the import page.
/// <paramref name="KeptUntil"/> is when the store removes it (see <see cref="DraftStore.Lifetime"/>).
/// </summary>
public sealed record OpenDraft(string Id, string Title, string SourceKind, DateTimeOffset KeptUntil);

/// <summary>Open drafts: listing, the "saved" marker and keeping half-typed input.</summary>
public sealed partial class DraftStore
{
    /// <summary>
    /// Drafts the person can still continue, newest first: read (or started by hand and
    /// typed into), not saved yet and not edits or restores of stored recipes (those carry
    /// a recipe id and are saved right away). Untouched empty own-recipe drafts are left out.
    /// Drafts with a save job still queued or running are filtered by the caller
    /// (<see cref="DraftSaving.IsSaving"/>): only the job queue knows them.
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
            if (!IsValidId(id) || IsSaved(id) || ReadOpen(id) is not { } draft)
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

    /// <summary>True when the draft was already saved as a recipe.</summary>
    public bool IsSaved(string id) => IsValidId(id) && File.Exists(SavedMarkerOf(id));

    /// <summary>
    /// Notes that the draft was saved as a recipe, so it no longer shows as open and cannot
    /// be discarded from the list. The draft itself stays until it expires (the status page
    /// can still lead back to it). Throws <see cref="IOException"/> or
    /// <see cref="UnauthorizedAccessException"/> when the marker cannot be written.
    /// </summary>
    /// <param name="id">The draft.</param>
    /// <param name="recipeId">The recipe it became, kept in the marker for <see cref="SavedAs"/>.</param>
    public void MarkSaved(string id, string? recipeId = null)
    {
        if (IsValidId(id) && Directory.Exists(FolderOf(id)))
        {
            _ = WriteWhole(SavedMarkerOf(id), recipeId ?? string.Empty);
        }
    }

    /// <summary>The recipe a saved draft became; null when it is not saved or its marker names none.</summary>
    public string? SavedAs(string id) =>
        IsSaved(id) && ReadText(SavedMarkerOf(id))?.Trim() is { Length: > 0 } recipeId ? recipeId : null;

    /// <summary>
    /// Keeps what was typed on the check page when saving failed (missing title, bad
    /// number): every field that is filled in and parses replaces the stored one; an empty
    /// title or empty ingredient or step list does not wipe what was read before.
    /// </summary>
    public void KeepTyped(string id, RecipeFormInput form)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (ReadDraftJson(id) is not { } json)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(form.Title))
        {
            json["title"] = form.Title.Trim();
        }

        if (form.IngredientLines.Count > 0)
        {
            json["ingredients"] = ToArray(form.IngredientLines);
            _ = json.Remove("doubts"); // by index: they no longer fit the typed lines
        }

        if (form.StepLines.Count > 0)
        {
            json["instructions"] = ToArray(form.StepLines);
        }

        if (form.SourceUrl is { } link && (string?)json["source_kind"] is "photo" or "text")
        {
            json["source_url"] = link;
        }

        KeepNumber(json, "prep_time_minutes", form.Prep, RecipeFormNumbers.TryMinutes(form.Prep, out var prep), prep);
        KeepNumber(json, "cook_time_minutes", form.Cook, RecipeFormNumbers.TryMinutes(form.Cook, out var cook), cook);
        KeepNumber(json, "total_time_minutes", form.Total, RecipeFormNumbers.TryMinutes(form.Total, out var total), total);
        KeepNumber(json, "servings", form.Servings, RecipeFormNumbers.TryServings(form.Servings, out var servings), servings);
        if (WriteDraftJson(id, json))
        {
            _ = Touch(id);
        }
    }

    /// <summary>A field that was not posted at all (null) keeps the stored value; an emptied one clears it.</summary>
    private static void KeepNumber(JsonObject json, string key, string? text, bool parsed, int? value)
    {
        if (text is not null && parsed)
        {
            json[key] = value;
        }
    }

    /// <summary>
    /// Sets the folder's time from the store's own clock: the expiry and the order of the open
    /// drafts go by it, and writing a file moves it to the machine's clock. False when the draft is gone.
    /// </summary>
    private bool Touch(string id)
    {
        try
        {
            Directory.SetLastWriteTimeUtc(FolderOf(id), time.GetUtcNow().UtcDateTime);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    private string SavedMarkerOf(string id) => Path.Combine(FolderOf(id), "saved");

    private OpenDraft? ReadOpen(string id)
    {
        try
        {
            if (!File.Exists(DraftFileOf(id)) || JsonNode.Parse(File.ReadAllText(DraftFileOf(id))) is not JsonObject json
                || json["id"] is not null)
            {
                return null;
            }

            var title = TextOf(json["title"])?.Trim() ?? string.Empty;
            return title.Length == 0 && Lines(json["ingredients"]).Count == 0
                ? null
                : new OpenDraft(id, title, TextOf(json["source_kind"]) ?? "text", default);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // One broken draft must not take the import page down: it simply does not show.
            return null;
        }
    }

    private static string? TextOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
