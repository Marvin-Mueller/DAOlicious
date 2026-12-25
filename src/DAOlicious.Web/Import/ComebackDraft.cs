using System.Text.Json;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>
/// What the ingest gets to draft a version of a missed dish (docs/features/bring-back.md):
/// the dish, the party's restriction keys and what the last version lacked. Never names or
/// other personal data, like <see cref="LeftoverDraftRequest"/>.
/// </summary>
/// <param name="Dish">The missed dish.</param>
/// <param name="Avoid">Restriction keys (<see cref="LeftoverDraftRequest.AvoidOf"/>).</param>
/// <param name="Servings">Portions the recipe is for.</param>
/// <param name="Like">Ingredient lines of the recipe that does not fit, when the wish started there.</param>
/// <param name="Previous">The version cooked last with what it lacked; null for the first one.</param>
/// <param name="Earlier">The versions before that, for what they lacked.</param>
public sealed record ComebackRequest(
    string Dish,
    IReadOnlyList<string> Avoid,
    int Servings,
    IReadOnlyList<string>? Like = null,
    ComebackVersion? Previous = null,
    IReadOnlyList<ComebackVersion>? Earlier = null)
{
    /// <summary>The <c>generate.json</c> the ingest reads (<c>bring_back.py</c>).</summary>
    public string ToJson()
    {
        var json = new Dictionary<string, object?>
        {
            ["dish"] = Dish,
            ["avoid"] = Avoid,
            ["servings"] = Servings,
            ["like"] = Like ?? [],
        };
        if (Previous is { } last)
        {
            json["previous"] = new { title = last.Title, ingredients = last.Ingredients, instructions = last.Instructions };
            json["missing"] = last.Missing ?? [];
            json["note"] = last.Note;
            json["earlier"] = (Earlier ?? []).Select(v => new { missing = v.Missing ?? [], note = v.Note }).ToList();
        }

        return JsonSerializer.Serialize(json);
    }
}

/// <summary>
/// What a draft means for the missed dish, kept next to it as <c>comeback.json</c> (the ingest
/// never reads it) and written into the household's extras once the recipe is saved.
/// </summary>
/// <param name="Dish">The missed dish.</param>
/// <param name="RecipeId">The recipe whose next version this is; null for a new dish.</param>
/// <param name="Replaces">The version it replaces, taken when the draft is saved; before that the version cooked, by its number, and what it lacked.</param>
/// <param name="Continues">The dish with all its versions so far, when this one becomes a recipe of its own because another household has the old one too.</param>
public sealed record ComebackDraft(string Dish, string? RecipeId = null, ComebackVersion? Replaces = null, ComebackDish? Continues = null);
