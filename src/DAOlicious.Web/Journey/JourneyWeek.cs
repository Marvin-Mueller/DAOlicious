using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Web.Journey;

/// <summary>
/// Which country's dish a week brings (docs/features/journey.md). Pure: the same week, the same
/// cooked countries and the same people give the same dish, so nothing is stored.
/// </summary>
public static class JourneyWeek
{
    /// <summary>
    /// The week's country. Every household has the same one unless it already cooked it in an
    /// earlier week or it does not suit; then another one steps in, which stays for the week.
    /// </summary>
    /// <param name="countries">All countries of the journey.</param>
    /// <param name="cooked">When each country was first cooked.</param>
    /// <param name="suits">Whether a country's dish can be cooked for the household.</param>
    /// <param name="day">Any day of the week.</param>
    /// <returns>The country, or null once every dish that suits was cooked.</returns>
    public static string? Pick(
        IEnumerable<string> countries, IReadOnlyDictionary<string, DateOnly> cooked, Func<string, bool> suits, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(countries);
        ArgumentNullException.ThrowIfNull(cooked);
        ArgumentNullException.ThrowIfNull(suits);
        var monday = MealPlan.WeekStart(day);
        var week = monday.DayNumber / 7;
        List<string> all = [.. countries];
        if (all.Count == 0)
        {
            return null;
        }

        // A round visits every country once, each round in another order.
        var round = week / all.Count;
        var planned = all.OrderBy(c => Mix(c, round)).ThenBy(c => c, StringComparer.Ordinal).ElementAt(week % all.Count);
        return Open(planned)
            ? planned
            : all.Where(Open).OrderBy(c => Mix(c, week)).ThenBy(c => c, StringComparer.Ordinal).FirstOrDefault();

        // Cooked this week still counts as open: the dish stays where it was.
        bool Open(string country)
        {
            return suits(country) && !(cooked.TryGetValue(country, out var on) && on < monday);
        }
    }

    /// <summary>FNV-1a: <see cref="string.GetHashCode()"/> changes with every start of the app.</summary>
    private static uint Mix(string country, int salt)
    {
        var hash = 2166136261u;
        foreach (var letter in string.Create(CultureInfo.InvariantCulture, $"{salt}:{country}:{salt}"))
        {
            hash = unchecked((hash ^ letter) * 16777619u);
        }

        return hash;
    }
}
