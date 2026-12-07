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
    /// Only compares the people's dislikes with the canonical names stored at import and, when
    /// shown translated, the translated items of the lines (no lookup); each note names the
    /// recipe's own line in the shown language.
    /// </summary>
    private static List<(TasteNote, string)> TasteNotes(DAOlicious.Data.RecipeDetail recipe, IEnumerable<PersonProfile> people) =>
        [.. TasteRule.Find(people, recipe.Ingredients.Select(i => i.CanonicalName),
                recipe.IsTranslated ? recipe.Ingredients.Select(i => i.Item) : null)
            .Select(note => (note, recipe.Ingredients.First(i =>
                string.Equals(i.CanonicalName.Trim(), note.Ingredient, StringComparison.Ordinal)
                || string.Equals(i.Item?.Trim(), note.Ingredient, StringComparison.Ordinal)).RawText))];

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
