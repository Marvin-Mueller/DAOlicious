using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Recipes;

/// <summary>Says where the rest of a dish went.</summary>
public static class CookedLeftText
{
    /// <summary>
    /// One line per place: "2 Portionen für morgen eingeplant (Mittagessen)" or "2 Portionen einfrieren, sobald
    /// sie abgekühlt sind". What waits for a histamine-sensitive meal comes with the advice to freeze it until then.
    /// </summary>
    public static IReadOnlyList<string> Places(CookedLeft left, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(t);
        var waiting = left.Waiting ?? [];
        List<string> places = [.. waiting.Select(w => Planned(w.Portions, w.Day, w.Meal))];
        if (waiting.Any(w => w.Histamine))
        {
            places.Add(t["Plan.Leftovers.ForLater"]);
        }

        if (left is { Eaten: { } day, Meal: { } meal })
        {
            places.Add(Planned(left.Portions, day, meal));
        }
        else if (left.Frozen)
        {
            places.Add(t.Plural("Cook.Left.Freeze", left.Portions));
        }

        return places;

        string Planned(int portions, DateOnly on, DAOlicious.Data.MealSlot slot)
        {
            return t.Plural("Cook.Left.Planned", portions, PlanDates.Relative(on, today, t, inline: true), PlanDates.Meal(slot, t));
        }
    }

    /// <summary>Why it is frozen, when nobody chose that and no line of <see cref="Places"/> says it; empty otherwise.</summary>
    public static string Reason(CookedLeft left, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(t);
        return left switch
        {
            { Frozen: true, Histamine: true } when left.Waiting?.Any(w => w.Histamine) != true => t["Cook.Left.Histamine"],
            { Frozen: true, FullDay: { } day } => t["Cook.Left.Full", PlanDates.Relative(day, today, t)],
            _ => "",
        };
    }
}
