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
            return path is not null && File.Exists(path) ? JsonSerializer.Deserialize<ComebackDraft>(File.ReadAllText(path), BookJson) : null;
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
    /// a recipe of its own that carries the versions on. What was missing stays with the version it
    /// was said about: it is left out when another one became the <paramref name="current"/> one meanwhile.
    /// </summary>
    public void SettleComeback(string id, ComebackVersion? replaced, ComebackDish? shared = null, int? current = null)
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

        var stillCurrent = current is null || comeback.Replaces?.Number == current;
        var cooked = replaced with
        {
            Missing = stillCurrent ? comeback.Replaces?.Missing : null,
            Note = stillCurrent ? comeback.Replaces?.Note : null,
        };
        if (shared is not null)
        {
            WriteComeback(id, new ComebackDraft(comeback.Dish, Continues: shared.Next(cooked)));
            return;
        }

        WriteComeback(id, comeback with { Replaces = cooked });
        var path = DraftFileOf(id);
        var json = JsonNode.Parse(File.ReadAllText(path))?.AsObject() ?? [];
        json["id"] = recipeId;
        File.WriteAllText(path, json.ToJsonString(Indented));
    }

    /// <summary>What stands in for what, or what is new, in the drafting model's words (shown on the check page).</summary>
    public IReadOnlyList<string> ChangesOf(string id)
    {
        var path = IsValidId(id) ? DraftFileOf(id) : null;
        return path is not null && File.Exists(path) ? Lines(JsonNode.Parse(File.ReadAllText(path))?["changes"]) : [];
    }

    private void WriteComeback(string id, ComebackDraft comeback) =>
        File.WriteAllText(Path.Combine(FolderOf(id), ComebackFile), JsonSerializer.Serialize(comeback, BookJson));
}
