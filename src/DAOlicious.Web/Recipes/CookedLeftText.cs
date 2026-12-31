using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Recipes;

/// <summary>Says where the rest of a dish went.</summary>
public static class CookedLeftText
{
    /// <summary>"2 Portionen für morgen eingeplant (Mittagessen)" or "2 Portionen einfrieren, sobald sie abgekühlt sind".</summary>
    public static string Place(CookedLeft left, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(t);
        return left is { Eaten: { } day, Meal: { } meal }
            ? t.Plural("Cook.Left.Planned", left.Portions, PlanDates.Relative(day, today, t, inline: true), PlanDates.Meal(meal, t))
            : t.Plural("Cook.Left.Freeze", left.Portions);
    }
}
