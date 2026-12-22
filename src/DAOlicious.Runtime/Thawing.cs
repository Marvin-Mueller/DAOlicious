namespace DAOlicious.Data;

/// <summary>
/// "Thaw it in the fridge tonight" on the today card: frozen fish and meat, and frozen portions
/// of a dish, planned for tomorrow want moving from the freezer to the fridge the evening
/// before, because thawing at room temperature lets histamine build up. Pure runtime rule over
/// the stored plan, the pantry rows and the stored flags (ADR 0001): no lookup, no scoring.
/// Whether the party is histamine-sensitive is decided by the caller, as for
/// <see cref="TodayGlance.FreshAhead"/>.
/// </summary>
public static class Thawing
{
    /// <summary>
    /// Tomorrow's meals, ordered by meal, that may want something thawed tonight: meals cooked
    /// that day and meals eaten from the freezer whose portions are not taken out yet. Meals eaten
    /// from an earlier cooking (<see cref="LeftoverRole.EatsEarlierCooking"/>) are left out.
    /// </summary>
    /// <param name="plan">The whole plan (any order).</param>
    /// <param name="today">The household's local date.</param>
    /// <param name="leftovers">Leftover roles from <see cref="Leftovers.Roles"/>.</param>
    public static IReadOnlyList<PlannedMeal> Tomorrow(
        IEnumerable<PlannedMeal> plan, DateOnly today, IReadOnlyDictionary<string, LeftoverRole> leftovers)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(leftovers);
        var tomorrow = today.AddDays(1);
        return [.. plan
            .Where(m => m.Day == tomorrow
                && !(m.FromFreezer && m.FreezerDone)
                && !(leftovers.TryGetValue(m.Id, out var role) && role.EatsEarlierCooking()))
            .OrderBy(m => m.Meal)];
    }

    /// <summary>
    /// The recipe's freshness-dependent ingredients (fish, minced meat, …) that a frozen pantry
    /// row covers, in recipe order, at most <see cref="FreshBuying.MaxNames"/>. Frozen portions
    /// of cooked dishes do not count here: a meal eaten from the freezer names the dish itself.
    /// </summary>
    public static IReadOnlyList<string> FrozenAtHome(RecipeDetail recipe, IReadOnlyList<PantryItem> pantry)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(pantry);
        return FreshBuying.Names(FreshBuying.Flags(recipe).Where(f => IsFrozenAtHome(f, pantry)));
    }

    /// <summary>Whether a frozen pantry row (not a cooked dish) stands for the flagged line.</summary>
    internal static bool IsFrozenAtHome(FlaggedIngredientDto flag, IReadOnlyList<PantryItem> pantry)
    {
        var name = string.IsNullOrWhiteSpace(flag.CanonicalName) ? flag.DisplayName : flag.CanonicalName;
        return pantry.Any(p => p.Department == Freezer.Department && !Freezer.IsDish(p) && PantryCoverage.Covers(p.Name, name));
    }
}
