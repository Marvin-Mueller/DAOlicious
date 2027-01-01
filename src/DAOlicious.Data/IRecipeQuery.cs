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
    /// The recipe's original text, also when the household keeps its own version of it (
    /// docs/features/our-version.md), where <see cref="GetById"/> returns that version instead.
    /// </summary>
    RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => GetById(id, language);

    /// <summary>
    /// Canonical ingredient names that occur in the recipes, for suggestions when a person
    /// lists what they do not like. At most <paramref name="max"/>, the most frequent ones,
    /// sorted alphabetically.
    /// </summary>
    IReadOnlyList<string> IngredientNames(int max = 800) => [];

    /// <summary>What to buy for the translated ingredient lines, in the languages of the chain; empty for German.</summary>
    IReadOnlyList<string> TranslatedIngredientNames(ContentLanguage language) => [];

    /// <summary>
    /// Store department the ingest stored per canonical ingredient name (the most frequent
    /// known one per name, case ignored), for guessing the department of an own shopping list
    /// entry (<see cref="ShoppingDepartments.Guess"/>). Names without a known department are
    /// left out.
    /// </summary>
    IReadOnlyDictionary<string, string> IngredientDepartments() => new Dictionary<string, string>();

    /// <summary>
    /// Drawn icon the ingest stored per name of a food (canonical name, the recipe's wording, its
    /// translations and the substitutes; case ignored), for the shopping list
    /// and the history (<see cref="ShoppingIcons"/>). Names without one single icon are left out.
    /// </summary>
    IReadOnlyDictionary<string, string> IngredientIcons() => new Dictionary<string, string>();

    /// <summary>
    /// Whether another household has the recipe too: its row is stored once (ADR 0036), so the
    /// ingest refuses to replace its text.
    /// </summary>
    bool IsShared(string id) => false;

    /// <summary>
    /// Written variants of a recipe (ADR 0034), as the ingest stored them; empty when
    /// none was written or the DB predates them. Which one shows for a party is decided by the
    /// caller from their flags and the household's review.
    /// </summary>
    IReadOnlyList<StoredVariant> Variants(string recipeId) => [];

    /// <summary>
    /// The photo colours the ingest stored (recipe_image_tones) by image path, so a list
    /// can tint a photo's place before it is painted; empty when none are stored.
    /// </summary>
    IReadOnlyDictionary<string, string> ImageTones() => new Dictionary<string, string>();

    /// <summary>
    /// The request household's homemade links (ADR 0073) with the linked recipes' titles; empty
    /// for a file without links. Read only: the ingest writes them.
    /// </summary>
    IReadOnlyList<StoredHomemadeLink> HomemadeLinks() => [];

    /// <summary>
    /// The request household's recipes whose original text has a line of <paramref name="ingredient"/>
    /// (compared as <see cref="StoredHomemadeLink.Key"/>), so the homemade sheets can say how many
    /// recipes a link reaches. Stored lines only.
    /// </summary>
    IReadOnlyList<string> RecipesWith(string ingredient) => [];

    /// <summary>
    /// The request household's recipes that are <paramref name="ingredient"/> by their title
    /// ("Unsere Gemüsebouillon" for Gemüsebouillon, <see cref="HomemadeTitles.Names"/>).
    /// </summary>
    IReadOnlyList<string> RecipesNamed(string ingredient) => [];

    /// <summary>
    /// The names of the household's ingredients in every other language, by canonical name (an empty
    /// list when none is known): from the flags and from the lines translated at import. Finds a word typed in one of these languages.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlyList<string>> TranslatedIngredients() => new Dictionary<string, IReadOnlyList<string>>();
}
