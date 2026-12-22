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
}
