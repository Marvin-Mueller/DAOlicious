using DAOlicious.Domain;

namespace DAOlicious.Web.Components.Pages;

/// <summary>
/// Helpers of the recipe page that keep the markup file under the size limit.
/// </summary>
public partial class RecipeDetail
{
    /// <summary>
    /// Posts and drafts cannot be fetched again; only recipe pages can. Fetching an edited
    /// recipe would throw the household's changes away.
    /// </summary>
    private bool CanRefetch => _recipe is { SourceUrl: var url } && !string.IsNullOrWhiteSpace(url) && url != "manual"
        && !IsEdited && !DAOlicious.Web.Import.DraftEndpoints.IsSocial(url);

    /// <summary>
    /// True when at least one preparation-time value is present.
    /// </summary>
    private bool HasPrepTimes =>
        _recipe is not null
        && (_recipe.PrepTimeMinutes is not null
            || _recipe.CookTimeMinutes is not null
            || _recipe.RestTimeMinutes is not null
            || _recipe.TotalTimeMinutes is not null);

    /// <summary>
    /// Only compares the people's dislikes with the canonical names stored at import (no lookup);
    /// each note names the recipe's own line in the shown language.
    /// </summary>
    private static List<(TasteNote, string)> TasteNotes(DAOlicious.Data.RecipeDetail recipe, IEnumerable<PersonProfile> people) =>
        [.. TasteRule.Find(people, recipe.Ingredients.Select(i => i.CanonicalName)).Select(note => (note,
            recipe.Ingredients.First(i => string.Equals(i.CanonicalName.Trim(), note.Ingredient, StringComparison.Ordinal)).RawText))];

    private void HandleRefresh()
    {
        if (_recipe is null || IsEdited || string.IsNullOrWhiteSpace(_recipe.SourceUrl))
        {
            return;
        }

        // Runs in the background; the status page returns here when it is done.
        var job = Jobs.EnqueueRecipe(_recipe.SourceUrl);
        Nav.NavigateTo($"/import/status/{job.Id}");
    }
}
