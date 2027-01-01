namespace DAOlicious.Data;

/// <summary>
/// The weekday a household usually does its big shopping on, learned from past trips
/// (docs/features/week-fill.md). Pure: the caller names the days, no clock.
/// </summary>
public static class ShoppingDay
{
    /// <summary>How far back trips count: habits change.</summary>
    public const int LookBackDays = 42;

    /// <summary>Ticked lines that make a day a shopping day; a carton of milk on the way home is none.</summary>
    public const int MinLines = 5;

    /// <summary>Weeks in which the weekday was a shopping day before it counts as usual.</summary>
    public const int MinWeeks = 3;

    /// <summary>The usual weekday; null while no day stands out. A tie goes to the day shopped on last.</summary>
    /// <param name="ticks">The household's local day of every line ticked off, in any order.</param>
    /// <param name="today">The household's today; today's own trip does not count yet.</param>
    public static DayOfWeek? Usual(IEnumerable<DateOnly> ticks, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        return ticks
            .Where(d => d < today && d >= today.AddDays(-LookBackDays))
            .GroupBy(d => d)
            .Where(g => g.Count() >= MinLines)
            .Select(g => g.Key)
            .GroupBy(d => d.DayOfWeek)
            .Where(g => g.Count() >= MinWeeks)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max())
            .Select(g => (DayOfWeek?)g.Key)
            .FirstOrDefault();
    }

    /// <summary>
    /// The week (its Monday) the next shopping is for, on the day before the usual day and on the day
    /// itself; null on other days. Late in the week that is the next one: a Saturday's shopping is not
    /// for the Sunday alone.
    /// </summary>
    public static DateOnly? WeekToPlan(DayOfWeek? usual, DateOnly today)
    {
        if (usual is not { } day || (today.DayOfWeek != day && today.AddDays(1).DayOfWeek != day))
        {
            return null;
        }

        var shopping = today.DayOfWeek == day ? today : today.AddDays(1);
        return MealPlan.WeekStart(shopping.AddDays(MinDaysLeft));
    }

    /// <summary>Days after the shopping that must still lie in the week for it to be the one shopped for.</summary>
    private const int MinDaysLeft = 3;
}
