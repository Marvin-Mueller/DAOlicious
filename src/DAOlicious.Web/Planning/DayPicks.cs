using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// A few fitting dishes per day of the week plan, planned with one tap (docs/features/week-fill.md).
/// The same dishes and order as "Fill the week" (<see cref="WeekFill"/>), each day starting further
/// down, so the days do not all offer the same. Pure runtime logic over the evaluated list.
/// </summary>
public static class DayPicks
{
    /// <summary>How many dishes a day offers.</summary>
    public const int Count = 3;

    /// <summary>The meal a day's dishes are for: the dinner, then the lunch; null when both are planned or the day is full.</summary>
    /// <param name="meals">What the day has already.</param>
    public static MealSlot? MealFor(IReadOnlyCollection<PlannedMeal> meals)
    {
        ArgumentNullException.ThrowIfNull(meals);
        return meals.Count < MealPlan.MaxPerDay && PlanLinks.NextMeal(meals) is var next && next != MealSlot.Breakfast && meals.All(m => m.Meal != next)
            ? next
            : null;
    }

    /// <summary>Dishes per day, best first; fewer than <see cref="Count"/> when the list has no more.</summary>
    /// <param name="evaluated">The recipe list, evaluated for the party (deleted ones left out).</param>
    /// <param name="planned">Planned recipes outside <paramref name="evaluated"/>, for variety.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="days">Days to offer dishes for, all of one week.</param>
    /// <param name="mode">Which recipes may be offered.</param>
    public static IReadOnlyDictionary<DateOnly, IReadOnlyList<RecipeListItem>> For(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyList<RecipeListItem> planned,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        IReadOnlyList<DateOnly> days,
        WeekFillMode mode)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(mode);
        var picks = new Dictionary<DateOnly, IReadOnlyList<RecipeListItem>>();
        if (days.Count == 0)
        {
            return picks;
        }

        var weekStart = MealPlan.WeekStart(days[0]);
        var order = WeekFill.Candidates(evaluated, extras, plan, weekStart, mode);
        var mains = WeekFill.MainsByDay(evaluated, planned, plan, weekStart.AddDays(-1), weekStart.AddDays(7));
        for (var i = 0; i < days.Count; i++)
        {
            var from = order.Count == 0 ? 0 : i * Count % order.Count;
            HashSet<string> around = [with(StringComparer.OrdinalIgnoreCase), .. Enumerable.Range(-1, 3).SelectMany(d => mains.GetValueOrDefault(days[i].AddDays(d)) ?? [])];
            // Stable sort: what repeats a main ingredient of the days around comes last, not never.
            picks[days[i]] = [.. order.Skip(from).Concat(order.Take(from)).OrderBy(c => c.Mains.Overlaps(around)).Take(Count).Select(c => c.Recipe)];
        }

        return picks;
    }
}
