namespace DAOlicious.Data;

/// <summary>
/// The household's own version of a recipe as its base text (wish 43b, docs/features/our-version.md):
/// <see cref="GetById"/> returns our version where the household keeps one, so the recipe page,
/// cooking mode, print, share, the week plan and the shopping list all follow it;
/// <see cref="GetOriginal"/> still reads the original. Reads stored rows only (ADR 0001).
/// </summary>
/// <param name="inner">The household's recipe query (its <see cref="IRecipeQuery.Variants"/> returns only its own rows).</param>
public sealed class OwnVersionRecipeQuery(IRecipeQuery inner) : RecipeQueryDecorator(inner)
{
    /// <inheritdoc />
    public override RecipeDetail? GetById(string id, ContentLanguage? language = null)
    {
        var original = Inner.GetById(id, language);
        if (original is null || Inner.Variants(id).FirstOrDefault(v => v.IsOwnVersion) is not { } own)
        {
            return original;
        }

        // Our version is German as the household wrote it: it is put on the German original
        // (StoredVariant.On), whatever the UI language (no translation, docs/features/our-version.md).
        var german = language?.IsOriginal != false ? original : Inner.GetById(id);
        return german is null ? original : OwnVersions.Apply(own, german);
    }

    /// <inheritdoc />
    public override RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => Inner.GetById(id, language);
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
    /// false for the household's own texts, which are edited in place (docs/features/our-version.md point 2).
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
        var sameLines = SameLines(own, original.Ingredients.Count);
        var sameSteps = steps == 0 && own.Instructions.Count == original.Instructions.Count;
        return own.On(original) with
        {
            Nutrition = own.Nutrition,
            Season = sameLines ? original.Season : null,
            Finds = sameLines ? original.Finds : null,
            Techniques = sameSteps ? original.Techniques : null,
            StepMedia = sameSteps ? original.StepMedia : null,
            StepTags = sameSteps ? original.StepTags : null,
            Own = new OwnVersionNote(
                lines,
                steps,
                own.Title is { } title && !string.Equals(title, original.Title, StringComparison.Ordinal) ? original.Title : null,
                OriginalChanged(own, original)),
        };
    }

    /// <summary>
    /// True when our version keeps the original's ingredient lines as they are (none changed,
    /// added or removed), so values keyed by the original's lines (season masks) still fit.
    /// </summary>
    public static bool SameLines(StoredVariant own, int originalLines)
    {
        ArgumentNullException.ThrowIfNull(own);
        return own.Ingredients.Count == originalLines
            && !own.Changes.Any(c => LineKinds.Contains(c.Kind, StringComparer.Ordinal));
    }

    /// <summary>
    /// True when the original's stored text hash differs from the one our version was made from:
    /// two stored strings compared, nothing computed (ADR 0001). False while either is unknown.
    /// </summary>
    public static bool OriginalChanged(StoredVariant own, RecipeDetail original)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(original);
        return own.SourceHash.Length > 0
            && original.SourceHash is { Length: > 0 } current
            && !string.Equals(own.SourceHash, current, StringComparison.Ordinal);
    }
}
