namespace DAOlicious.Data;

/// <summary>
/// The household's own version of a recipe as its base text (wish 43b, docs/plans/our-version.md):
/// <see cref="GetById"/> returns our version where the household keeps one, so the recipe page,
/// cooking mode, print, share, the week plan and the shopping list all follow it;
/// <see cref="GetOriginal"/> still reads the original. Reads stored rows only (ADR 0001).
/// </summary>
/// <param name="inner">The household's recipe query (its <see cref="IRecipeQuery.Variants"/> returns only its own rows).</param>
public sealed class OwnVersionRecipeQuery(IRecipeQuery inner) : IRecipeQuery
{
    /// <summary>The query it reads from.</summary>
    public IRecipeQuery Inner => inner;

    /// <inheritdoc />
    public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) => inner.Query(filter);

    /// <inheritdoc />
    public RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        var original = inner.GetById(id, language);
        if (original is null || inner.Variants(id).FirstOrDefault(v => v.IsOwnVersion) is not { } own)
        {
            return original;
        }

        // Our version is German as the household wrote it: it is put on the German original
        // (StoredVariant.On), whatever the UI language (no translation, docs/plans/our-version.md).
        var german = language?.IsOriginal != false ? original : inner.GetById(id);
        return german is null ? original : OwnVersions.Apply(own, german);
    }

    /// <inheritdoc />
    public RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => inner.GetById(id, language);

    /// <inheritdoc />
    public IReadOnlyList<string> IngredientNames(int max = 800) => inner.IngredientNames(max);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> IngredientDepartments() => inner.IngredientDepartments();

    /// <inheritdoc />
    public IReadOnlyList<StoredVariant> Variants(string recipeId) => inner.Variants(recipeId);
}

/// <summary>Puts a household's own version on its original (wish 43b). Pure.</summary>
public static class OwnVersions
{
    /// <summary>Kinds of an own version's changes that count as an ingredient line.</summary>
    private static readonly string[] LineKinds = ["ingredient", "new_ingredient", "removed_ingredient"];

    /// <summary>Kinds of an own version's changes that count as a step.</summary>
    private static readonly string[] StepKinds = ["step", "removed_step"];

    /// <summary>Origins of the household's own texts (typed, photographed, edited, drafted and checked): edited in place.</summary>
    private static readonly string[] OwnTextOrigins = ["photo", "text", "edited", "generated"];

    /// <summary>
    /// True when editing a recipe of <paramref name="origin"/> keeps the original and saves our
    /// version instead (a text from elsewhere: a link, a portal, the extension, a social post);
    /// false for the household's own texts, which are edited in place (docs/plans/our-version.md point 2).
    /// </summary>
    public static bool KeepsOriginal(string? origin) => !OwnTextOrigins.Contains(origin, StringComparer.Ordinal);

    /// <summary>
    /// <paramref name="own"/> as the recipe detail on top of the German, unevaluated
    /// <paramref name="original"/>, with <see cref="RecipeDetail.Own"/> naming what changed.
    /// Values keyed by the original's lines or steps stay only where they still fit: nutrition
    /// (per original line and flag) only when our version brings its own, the season while no
    /// ingredient line changed, step pictures, techniques and step tags while no step changed.
    /// </summary>
    public static RecipeDetail Apply(StoredVariant own, RecipeDetail original)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(original);
        var lines = own.Changes.Count(c => LineKinds.Contains(c.Kind, StringComparer.Ordinal));
        var steps = own.Changes.Count(c => StepKinds.Contains(c.Kind, StringComparer.Ordinal));
        var sameLines = lines == 0 && own.Ingredients.Count == original.Ingredients.Count;
        var sameSteps = steps == 0 && own.Instructions.Count == original.Instructions.Count;
        return own.On(original) with
        {
            Nutrition = own.Nutrition,
            Season = sameLines ? original.Season : null,
            Techniques = sameSteps ? original.Techniques : null,
            StepMedia = sameSteps ? original.StepMedia : null,
            StepTags = sameSteps ? original.StepTags : null,
            Own = new OwnVersionNote(
                lines,
                steps,
                own.Title is { } title && !string.Equals(title, original.Title, StringComparison.Ordinal) ? original.Title : null),
        };
    }
}
