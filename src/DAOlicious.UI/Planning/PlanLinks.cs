using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Web.Planning;

/// <summary>Addresses in the week plan.</summary>
public static class PlanLinks
{
    /// <summary>Page of the week plan.</summary>
    public const string Page = "/week";

    /// <summary>Query parameter with a day of the shown week.</summary>
    public const string WeekParam = "from";

    /// <summary>Address of the week that contains <paramref name="day"/>.</summary>
    public static string Week(DateOnly day) => $"{Page}?{WeekParam}={PlanDays.Iso(MealPlan.WeekStart(day))}";

    /// <summary>Element id of a day's heading.</summary>
    public static string DayId(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"day-{day.DayNumber}");

    /// <summary>Address of a day in its week.</summary>
    public static string Day(DateOnly day) => $"{Week(day)}#{DayId(day)}";

    /// <summary>Address that asks for a recipe for one meal; the app shows a sheet, the web its recipe list.</summary>
    public static string Choose(DateOnly day, MealSlot meal) => $"{Page}/choose?{Slot(day, meal)}";

    /// <summary>Address of the app's sheet for one planned dish.</summary>
    public static string Meal(string mealId) => $"{Page}/meal/{Uri.EscapeDataString(mealId)}";

    /// <summary>A day and meal as query, without the question mark.</summary>
    public static string Slot(DateOnly day, MealSlot meal) => $"day={PlanDays.Iso(day)}&meal={meal}";

    /// <summary>The meal to offer next for a day: dinner first, then lunch, then breakfast.</summary>
    /// <param name="planned">What the day has already.</param>
    public static MealSlot NextMeal(IEnumerable<PlannedMeal> planned)
    {
        var taken = planned.Select(m => m.Meal).ToHashSet();
        return Offered.FirstOrDefault(meal => !taken.Contains(meal), MealSlot.Dinner);
    }

    private static readonly MealSlot[] Offered = [MealSlot.Dinner, MealSlot.Lunch, MealSlot.Breakfast];
}
