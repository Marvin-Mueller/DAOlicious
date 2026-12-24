using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Planning;

/// <summary>Texts of the printed menu (docs/features/menu-booklet.md).</summary>
public static class MenuText
{
    /// <summary>What a dish is on the menu: the course of an occasion, else the meal.</summary>
    public static string Label(MenuDish dish, Texts t)
    {
        ArgumentNullException.ThrowIfNull(dish);
        return dish.Course is { } course ? PlanOccasionText.Course(course, t) : PlanDates.Meal(dish.Meal.Meal, t);
    }

    /// <summary>"Hauptgang · Donnerstag, 24. Dezember": the line above a recipe's name.</summary>
    public static string Kicker(MenuDish dish, Texts t)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(t);
        return $"{Label(dish, t)} · {Day(dish.Meal.Day, t)}";
    }

    /// <summary>"Donnerstag, 24. Dezember", with the time for an occasion, or the first and last day.</summary>
    public static string Dates(MenuRange range, Texts t)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(t);
        return range switch
        {
            { Occasion: { } o } => t["Plan.Occasion.Meta", Day(o.Day, t), o.ServeAt.ToString("t", t.Language.Culture)],
            _ when range.From == range.To => Day(range.From, t),
            _ => t["Plan.WeekRange", PlanDates.Date(range.From, t), PlanDates.Date(range.To, t)],
        };
    }

    /// <summary>Days of the menu inside a sentence: weekdays, with the date once a weekday can come twice.</summary>
    public static string Days(IEnumerable<DateOnly> days, MenuRange range, Texts t)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(range);
        var oneWeek = range.To.DayNumber - range.From.DayNumber < 7;
        return string.Join(" / ", days.Select(d => oneWeek ? PlanDates.Weekday(d, t) : Day(d, t)));
    }

    /// <summary>
    /// "Vorgekocht am Mittwoch" (with the date from a week before the meal on, when the weekday
    /// alone reads as the meal's own day), or that it comes out of the freezer; null for a dish
    /// cooked for its meal.
    /// </summary>
    public static string? Kept(MenuDish dish, Texts t)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(t);
        string On(DateOnly day)
        {
            return dish.Meal.Day.DayNumber - day.DayNumber < 7 ? PlanDates.Weekday(day, t) : Day(day, t);
        }

        return dish switch
        {
            { CookedOn: { } day, Frozen: true } => t["Booklet.CookedOn.Frozen", On(day)],
            { CookedOn: { } day } => t["Booklet.CookedOn", On(day)],
            { Frozen: true } => t["Booklet.Frozen"],
            _ => null,
        };
    }

    private static string Day(DateOnly day, Texts t) => t["Plan.DayDate", PlanDates.Weekday(day, t), PlanDates.Date(day, t)];
}
