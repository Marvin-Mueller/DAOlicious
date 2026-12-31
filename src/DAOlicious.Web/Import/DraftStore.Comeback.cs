using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>Drafts that bring back a missed dish (docs/features/bring-back.md).</summary>
public sealed partial class DraftStore
{
    private const string ComebackFile = "comeback.json";

    /// <summary>
    /// Creates the draft folder for a version of a missed dish and returns its id, or null when
    /// today's cap is reached (<see cref="MaxGeneratedPerDay"/>, shared with drafts from leftovers).
    /// </summary>
    public string? CreateComeback(ComebackRequest request, ComebackDraft comeback, string back)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(comeback);
        if (CreateGenerated(request.ToJson(), back) is not { } id)
        {
            return null;
        }

        WriteComeback(id, comeback);
        return id;
    }

    /// <summary>
    /// Writes an earlier version as a ready draft for its recipe (no reading step): saving it
    /// rates it and makes it the newest version. Returns the draft id.
    /// </summary>
    public string CreateComebackAgain(RecipeEdit edit, ComebackDraft comeback)
    {
        ArgumentNullException.ThrowIfNull(comeback);
        var id = CreateReady(edit, GeneratedKind);
        WriteComeback(id, comeback);
        return id;
    }

    /// <summary>What the draft means for a missed dish; null for any other draft (or an unreadable file).</summary>
    public ComebackDraft? Comeback(string id)
    {
        var path = IsValidId(id) ? Path.Combine(FolderOf(id), ComebackFile) : null;
        try
        {
            return path is not null && ReadText(path) is { } text ? JsonSerializer.Deserialize<ComebackDraft>(text, BookJson) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Settles on saving which recipe the draft becomes: with <paramref name="replaced"/>, the
    /// recipe's text right now, it replaces that recipe; without (the recipe is gone) it is a new one.
    /// With <paramref name="shared"/>, the dish of a recipe another household has too, it becomes
    /// a recipe of its own that carries the versions on.
    /// </summary>
    public void SettleComeback(string id, ComebackVersion? replaced, ComebackDish? shared = null)
    {
        if (Comeback(id) is not { RecipeId: { } recipeId } comeback)
        {
            return;
        }

        if (replaced is null)
        {
            WriteComeback(id, new ComebackDraft(comeback.Dish));
            return;
        }

        // Keeps the number of the version the answer was about: the dish compares it when it counts.
        var cooked = replaced with
        {
            Number = comeback.Replaces?.Number ?? 0,
            Missing = comeback.Replaces?.Missing,
            Note = comeback.Replaces?.Note,
        };
        if (shared is not null)
        {
            WriteComeback(id, new ComebackDraft(comeback.Dish, Continues: shared.Next(cooked)));
            return;
        }

        WriteComeback(id, comeback with { Replaces = cooked });
        if (ReadDraftJson(id) is { } json)
        {
            json["id"] = recipeId;
            _ = WriteDraftJson(id, json);
        }
    }

    /// <summary>What stands in for what, or what is new, in the drafting model's words (shown on the check page).</summary>
    public IReadOnlyList<string> ChangesOf(string id)
    {
        return ReadDraftJson(id) is { } json ? Lines(json["changes"]) : [];
    }

    /// <summary>
    /// Keeps the form sent from an old page of a draft that is saved already, so its text is still
    /// there when the person comes back from the recipe.
    /// </summary>
    public void KeepUnsaved<TForm>(string id, TForm form) where TForm : RecipeFormInput =>
        _ = WriteWhole(UnsavedFileOf(id), JsonSerializer.Serialize(form, BookJson));

    /// <summary>The form kept by <see cref="KeepUnsaved"/>; null when there is none (or the file is unreadable).</summary>
    public TForm? Unsaved<TForm>(string id) where TForm : RecipeFormInput
    {
        try
        {
            return ReadText(UnsavedFileOf(id)) is { } text ? JsonSerializer.Deserialize<TForm>(text, BookJson) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Drops the form kept by <see cref="KeepUnsaved"/>.</summary>
    public void DropUnsaved(string id) => DeleteFile(UnsavedFileOf(id));

    private string UnsavedFileOf(string id) => Path.Combine(FolderOf(id), "unsaved.json");

    private void WriteComeback(string id, ComebackDraft comeback) =>
        _ = WriteWhole(Path.Combine(FolderOf(id), ComebackFile), JsonSerializer.Serialize(comeback, BookJson));
}
