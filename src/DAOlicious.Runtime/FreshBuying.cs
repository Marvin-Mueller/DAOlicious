namespace DAOlicious.Data;

/// <summary>
/// "Buy it fresh" guidance for the week plan. Fish and meat gain histamine while they wait;
/// the ingest stores this per flag as <see cref="FlaggedIngredientDto.FreshnessDependent"/>
/// (SIGHI). A dish later in the week therefore wants those ingredients bought on the cooking
/// day or frozen. Pure runtime rule over the stored flags (ADR 0001): no lookup, no scoring.
/// </summary>
public static class FreshBuying
{
    /// <summary>Most names listed in one hint; more would make the line hard to read.</summary>
    public const int MaxNames = 3;

    /// <summary>
    /// Display names of the recipe's freshness-dependent ingredients, in recipe order, without
    /// duplicates, at most <see cref="MaxNames"/>. Pass the recipe as read from the DB (not
    /// evaluated): with "fish and meat really fresh" on, evaluation drops exactly these flags.
    /// </summary>
    public static IReadOnlyList<string> Items(RecipeDetail recipe) => Items(recipe, []);

    /// <summary>
    /// As <see cref="Items(RecipeDetail)"/>, without the ingredients already frozen at home
    /// (<see cref="Thawing.FrozenAtHome"/>): those are not bought, they want thawing instead.
    /// </summary>
    public static IReadOnlyList<string> Items(RecipeDetail recipe, IReadOnlyList<PantryItem> pantry)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(pantry);
        return Names(Flags(recipe).Where(f => !Thawing.IsFrozenAtHome(f, pantry)));
    }

    /// <summary>The recipe's freshness-dependent flags with a name, in recipe order.</summary>
    internal static IEnumerable<FlaggedIngredientDto> Flags(RecipeDetail recipe) =>
        recipe.Flags.Where(f => f.FreshnessDependent && !string.IsNullOrWhiteSpace(f.DisplayName));

    /// <summary>Trimmed display names without duplicates, at most <see cref="MaxNames"/>.</summary>
    internal static IReadOnlyList<string> Names(IEnumerable<FlaggedIngredientDto> flags) =>
        [.. flags.Select(f => f.DisplayName.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxNames)];
}
