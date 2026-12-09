using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's recipe reader with its substitute experience applied (wish 36c, docs/features/substitutes.md
/// decision 5): every recipe detail comes with each flag's substitutes in the household's order,
/// so every page and endpoint that evaluates it (recipe page, adapted view, shopping list,
/// cooking mode, diary nutrition) picks the same substitute. The order is read from the German
/// detail (the stored keys) and applied to the one in the asked language. Lists, ingredient
/// names and variants pass through: they carry no substitute choice. Runtime path: two cached
/// reads and a sort, no knowledge base.
/// </summary>
/// <param name="inner">The household's recipe DB.</param>
/// <param name="experience">The household's answers to "Hat der Ersatz geklappt?".</param>
public sealed class RankedRecipeQuery(IRecipeQuery inner, SubstituteExperienceStore experience) : IRecipeQuery, IIngredientCatalog
{
    /// <summary>The household's recipe DB behind this reader.</summary>
    public IRecipeQuery Inner => inner;

    /// <inheritdoc />
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => inner.Query(filter);

    /// <inheritdoc />
    public RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
        Ranked(inner.GetById(id, language), language, () => inner.GetById(id));

    /// <inheritdoc />
    public RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) =>
        Ranked(inner.GetOriginal(id, language), language, () => inner.GetOriginal(id));

    private RecipeDetail? Ranked(RecipeDetail? detail, ContentLanguage? language, Func<RecipeDetail?> germanText)
    {
        if (detail?.Flags.Any(f => f.Alternatives is { Count: > 1 }) != true)
        {
            return detail;
        }

        var answers = experience.All();
        if (answers.Count == 0)
        {
            return detail;
        }

        var german = language?.IsOriginal != false ? detail : germanText();
        return german is null ? detail : SubstituteRanking.Apply(detail, SubstituteRanking.Orders(german, experience.Balance()));
    }

    /// <inheritdoc />
    public IReadOnlyList<string> IngredientNames(int max = 800) => inner.IngredientNames(max);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> IngredientDepartments() => inner.IngredientDepartments();

    /// <inheritdoc />
    public IReadOnlyList<StoredVariant> Variants(string recipeId) => inner.Variants(recipeId);

    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
        (inner as IIngredientCatalog ?? NoIngredientCatalog.Instance).FindIngredient(query, language, excludeIds);
}
