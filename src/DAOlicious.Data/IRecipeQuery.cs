namespace DAOlicious.Data;

/// <summary>
/// Runtime path: read-only query of the pre-computed recipe DB.
/// No scoring, no writing, no network — deterministic.
/// </summary>
public interface IRecipeQuery
{
    /// <summary>
    /// Returns the filtered recipe list.
    /// Filters via pre-computed verdict index (no scoring at runtime).
    /// </summary>
    IReadOnlyList<RecipeListItem> Query(RecipeFilter filter);

    /// <summary>
    /// Loads a single recipe with fully deserialised flags.
    /// </summary>
    /// <param name="id">Recipe id.</param>
    /// <param name="language">Language for the recipe text and flag names; null = German original.</param>
    /// <returns>Detail record, or null if the id was not found.</returns>
    RecipeDetail? GetById(string id, ContentLanguage? language = null);

    /// <summary>
    /// Canonical ingredient names that occur in the recipes, for suggestions when a person
    /// lists what they do not like. At most <paramref name="max"/>, the most frequent ones,
    /// sorted alphabetically.
    /// </summary>
    IReadOnlyList<string> IngredientNames(int max = 800) => [];
}
