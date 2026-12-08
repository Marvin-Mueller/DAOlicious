using DAOlicious.Domain;
using Microsoft.AspNetCore.Components;

namespace DAOlicious.Web.Components.Pages;

/// <summary>
/// Helpers of the recipe page that keep the markup file under the size limit.
/// </summary>
public partial class RecipeDetail
{
    /// <summary>"?fassung=original": the recipe as written instead of the adapted view (ADR 0034).</summary>
    [SupplyParameterFromQuery(Name = UI.RecipeAdaptSwitch.Param)]
    private string? VersionRaw { get; set; }

    /// <summary>The recipe as the party can cook it; null when no substitute changes anything or Red.</summary>
    private DAOlicious.Data.AdaptedRecipe? _adapted;

    private bool ShowAdapted => _adapted is not null && VersionRaw != "original";

    /// <summary>
    /// Only compares the people's dislikes with the canonical names stored at import and, when
    /// shown translated, the translated items of the lines (no lookup); each note names the
    /// recipe's own line in the shown language. Hot lines (stamped at ingest, docs/plans/kids.md point 4)
    /// follow for each person who likes it mild, unless a dislike note already names that line
    /// for the same person.
    /// </summary>
    private static List<(TasteNote, string)> TasteNotes(DAOlicious.Data.RecipeDetail recipe, IReadOnlyList<PersonProfile> people)
    {
        List<(TasteNote Note, string Line)> dislikes =
        [
            .. TasteRule.Find(people, recipe.Ingredients.Select(i => i.CanonicalName),
                    recipe.IsTranslated ? recipe.Ingredients.Select(i => i.Item) : null)
                .Select(note => (note, recipe.Ingredients.First(i =>
                    string.Equals(i.CanonicalName.Trim(), note.Ingredient, StringComparison.Ordinal)
                    || string.Equals(i.Item?.Trim(), note.Ingredient, StringComparison.Ordinal)).RawText)),
        ];
        var hot = TasteRule.FindHot(people, recipe.Ingredients.Where(i => i.Hot).Select(i => i.RawText))
            .Where(note => !dislikes.Exists(d => d.Note.Person == note.Person && d.Line == note.Ingredient))
            .Select(note => (note, note.Ingredient));
        return [.. dislikes, .. hot];
    }
}
