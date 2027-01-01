namespace DAOlicious.Data;

/// <summary>
/// A recipe reader on top of another one that changes only some reads: everything it does not
/// override passes through to <see cref="Inner"/> (substitute order; own versions),
/// "check ingredient" too when the reader underneath answers it.
/// </summary>
/// <param name="inner">The reader underneath.</param>
public abstract class RecipeQueryDecorator(IRecipeQuery inner) : IRecipeQuery, IIngredientCatalog
{
    /// <summary>The reader underneath.</summary>
    public IRecipeQuery Inner => inner;

    /// <inheritdoc />
    public virtual IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => inner.Query(filter);

    /// <inheritdoc />
    public virtual RecipeDetail? GetById(string id, ContentLanguage? language = null) => inner.GetById(id, language);

    /// <inheritdoc />
    public virtual RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => inner.GetOriginal(id, language);

    /// <inheritdoc />
    public IReadOnlyList<string> IngredientNames(int max = 800) => inner.IngredientNames(max);

    /// <inheritdoc />
    public IReadOnlyList<string> TranslatedIngredientNames(ContentLanguage language) => inner.TranslatedIngredientNames(language);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> IngredientDepartments() => inner.IngredientDepartments();

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> IngredientIcons() => inner.IngredientIcons();

    /// <inheritdoc />
    public bool IsShared(string id) => inner.IsShared(id);

    /// <inheritdoc />
    public virtual IReadOnlyList<StoredVariant> Variants(string recipeId) => inner.Variants(recipeId);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> ImageTones() => inner.ImageTones();

    /// <inheritdoc />
    public IReadOnlyList<StoredHomemadeLink> HomemadeLinks() => inner.HomemadeLinks();

    /// <inheritdoc />
    public IReadOnlyList<string> RecipesWith(string ingredient) => inner.RecipesWith(ingredient);

    /// <inheritdoc />
    public IReadOnlyList<string> RecipesNamed(string ingredient) => inner.RecipesNamed(ingredient);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, IReadOnlyList<string>> TranslatedIngredients() => inner.TranslatedIngredients();

    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
        (inner as IIngredientCatalog ?? NoIngredientCatalog.Instance).FindIngredient(query, language, excludeIds);

    /// <inheritdoc />
    public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null) =>
        (inner as IIngredientCatalog ?? NoIngredientCatalog.Instance).Ingredients(excludeIds);
}
