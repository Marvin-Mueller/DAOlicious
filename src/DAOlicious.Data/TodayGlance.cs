namespace DAOlicious.Data;

/// <summary>
/// "Today at a glance" on the start page: which planned meals belong to today, and which
/// planned meals of the next days want a "buy it fresh" reminder. Pure runtime rule over the
/// stored plan (ADR 0001): no lookup, no scoring. The reminder names come from
/// <see cref="FreshBuying.Items"/> over the stored flags.
/// </summary>
public static class TodayGlance
{
    /// <summary>How many days after today a fresh-buying reminder looks ahead.</summary>
    public const int LookAheadDays = 3;

    /// <summary>Today's planned meals, breakfast first, in insertion order within a meal.</summary>
    public static IReadOnlyList<PlannedMeal> Today(IEnumerable<PlannedMeal> plan, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return [.. plan.Where(m => m.Day == today).OrderBy(m => m.Meal)];
    }

    /// <summary>
    /// Whether the usual time of a meal has passed: breakfast at 11, lunch at 15, dinner never.
    /// The start page then puts the next dish on top, also when nobody logs what was cooked.
    /// </summary>
    public static bool IsOver(MealSlot meal, TimeOnly now) =>
        (meal == MealSlot.Breakfast && now.Hour >= 11) || (meal == MealSlot.Lunch && now.Hour >= 15);

    /// <summary>
    /// Meals of the next <see cref="LookAheadDays"/> days (not today) that may need fish or
    /// meat bought fresh, ordered by day and meal. Meals eaten as yesterday's leftovers or from
    /// the freezer are left out: nothing is bought for them. Whether the party is histamine-sensitive and
    /// whether the recipe has such ingredients is decided by the caller.
    /// </summary>
    /// <param name="plan">The whole plan (any order).</param>
    /// <param name="today">The household's local date.</param>
    /// <param name="leftovers">Leftover roles from <see cref="Leftovers.Roles"/>.</param>
    public static IReadOnlyList<PlannedMeal> FreshAhead(
        IEnumerable<PlannedMeal> plan, DateOnly today, IReadOnlyDictionary<string, LeftoverRole> leftovers)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(leftovers);
        var last = today.AddDays(LookAheadDays);
        return [.. plan
            .Where(m => m.Day > today && m.Day <= last && !m.FromFreezer
                && !(leftovers.TryGetValue(m.Id, out var role) && role.EatsEarlierCooking()))
            .OrderBy(m => m.Day)
            .ThenBy(m => m.Meal)];
    }
}
