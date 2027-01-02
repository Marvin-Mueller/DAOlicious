using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// What the recipe list derives from a recipe's stored lines and flags: the same on the server,
/// over its cached rows, and on the device, over the stored recipes (ADR 0072).
/// </summary>
public static class RecipeListFacts
{
    /// <summary>
    /// A stored recipe as the list shows it to a party. Scores stay out: the stored recipe the
    /// device keeps does not carry them.
    /// </summary>
    /// <param name="stored">The recipe as read, not rated for anyone yet.</param>
    /// <param name="addedAt">When it first came in.</param>
    /// <param name="audience">The settings of everyone it is for.</param>
    public static RecipeListItem ListItem(this RecipeDetail stored, string? addedAt, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(stored);
        var (verdict, unfixable, relevant, uncertain) = RecipeEvaluation.Evaluate(stored.Flags, stored.Ingredients, audience);
        var (search, canonical) = NamesOf(stored.Ingredients);
        return new RecipeListItem(
            stored.Id, stored.Title, stored.SourceUrl, verdict, unfixable, Summary(relevant), stored.HasLegacyFlags,
            stored.ImagePath, stored.TotalTimeMinutes ?? Sum(stored.PrepTimeMinutes, stored.CookTimeMinutes), search, stored.Tags,
            addedAt, stored.HasLegacyFlags ? null : ContainedTraits(stored.Flags), canonical,
            MainIngredients: MainNames(stored.Ingredients), Season: stored.Season, Swaps: Swaps(relevant),
            Unchecked: Unchecked(uncertain, stored.Flags, audience), Hot: stored.Ingredients.Any(i => i.Hot), Oven: stored.StepTags?.NeedsOven());
    }

    private static int? Sum(int? prep, int? cook) => prep is null && cook is null ? null : (prep ?? 0) + (cook ?? 0);

    /// <summary>Everything the recipe contains as written, before any substitution (diet filter).</summary>
    public static FoodTraits ContainedTraits(IEnumerable<FlaggedIngredientDto> flags) =>
        flags.Aggregate(FoodTraits.None, (all, f) => all | RecipeEvaluation.ParseTraits(f.Contains));

    /// <summary>
    /// Ingredient names for search (canonical name, else the raw line) and the canonical names
    /// alone, for tastes.
    /// </summary>
    public static (string[] Search, string[] Canonical) NamesOf(IReadOnlyList<RecipeIngredientDto> ingredients) => (
        [.. ingredients
            .Select(i => string.IsNullOrWhiteSpace(i.CanonicalName) ? i.RawText : i.CanonicalName)
            .Where(n => !string.IsNullOrWhiteSpace(n))],
        [.. ingredients.Select(i => i.CanonicalName ?? "").Where(n => !string.IsNullOrWhiteSpace(n))]);

    /// <summary>
    /// Canonical names of the lines the ingest rated as defining the dish (role "Defining"):
    /// what a recipe is "made of", for variety in the week plan; a food the title names only as
    /// a side ("salmon with asparagus") is not among them, on purpose. Empty when no role was stored.
    /// </summary>
    public static string[] MainNames(IEnumerable<RecipeIngredientDto> ingredients) =>
        [.. ingredients
            .Where(i => string.Equals(i.Role, nameof(StructuralRole.Defining), StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(i.CanonicalName))
            .Select(i => i.CanonicalName)
            .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// When the verdict is uncertain (ADR 0074): the names of the lines no list knows that count
    /// for the audience, in the chosen language; otherwise null.
    /// </summary>
    public static string[]? Unchecked(
        bool uncertain, IEnumerable<FlaggedIngredientDto> flags, IReadOnlyList<IntoleranceSettings> audience, Func<FlaggedIngredientDto, string>? nameOf = null) =>
        uncertain
            ? [.. Summary(flags.Where(f => f.Gap is not null && KnowledgeGapRule.CountsForAny(RecipeEvaluation.ToDomain(f), audience)), nameOf)
                .Distinct(StringComparer.OrdinalIgnoreCase)]
            : null;

    /// <summary>Display names of the flags behind a verdict, in the chosen language.</summary>
    public static string[] Summary(IEnumerable<FlaggedIngredientDto> relevant, Func<FlaggedIngredientDto, string>? nameOf = null) =>
        [.. relevant
            .Where(f => !string.IsNullOrWhiteSpace(f.DisplayName))
            .Select(nameOf ?? (f => f.DisplayName))];

    /// <summary>
    /// The real swaps among the party's relevant flags (no label checks), by line: what
    /// "Cook with what I have" looks for at home instead of the original. Kept in the original
    /// language, like the canonical names and the pantry rows it is compared with.
    /// </summary>
    public static LineSwap[]? Swaps(IEnumerable<FlaggedIngredientDto> relevant)
    {
        LineSwap[] swaps = [.. relevant
            .Where(f => !string.IsNullOrWhiteSpace(f.CanonicalName)
                && f.SuggestedSubstitution is { LabelCheck: false, ToDisplay.Length: > 0 })
            .Select(f => new LineSwap(f.CanonicalName!.Trim(), WithoutBrackets(f.SuggestedSubstitution!.ToDisplay)))
            .Where(s => s.Substitute.Length > 0)];
        return swaps.Length == 0 ? null : swaps;
    }

    /// <summary>"Kokosmilch (Dose)" as "Kokosmilch".</summary>
    private static string WithoutBrackets(string name)
    {
        var bracket = name.IndexOf('(', StringComparison.Ordinal);
        return (bracket >= 0 ? name[..bracket] : name).Trim();
    }
}
