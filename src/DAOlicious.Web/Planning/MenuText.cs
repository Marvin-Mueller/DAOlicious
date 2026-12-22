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

    private static string Day(DateOnly day, Texts t) => t["Plan.DayDate", PlanDates.Weekday(day, t), PlanDates.Date(day, t)];
}
