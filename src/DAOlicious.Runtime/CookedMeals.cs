using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>"Cooked": today's planned dish goes into the diary of everyone it was planned for, once a day.</summary>
public static class CookedMeals
{
    /// <summary>
    /// The people of <paramref name="party"/> who have no meal of <paramref name="recipeId"/> on
    /// <paramref name="day"/> yet, in party order.
    /// </summary>
    /// <param name="party">The planned meal's people whose diary may be written.</param>
    /// <param name="entriesOf">A person's diary entries.</param>
    /// <param name="recipeId">The planned recipe.</param>
    /// <param name="day">The local day.</param>
    /// <param name="localDate">Local day of a stored time.</param>
    public static IReadOnlyList<PersonProfile> Open(
        IEnumerable<PersonProfile> party,
        Func<string, IReadOnlyList<DiaryEntry>> entriesOf,
        string recipeId,
        DateOnly day,
        Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(entriesOf);
        ArgumentNullException.ThrowIfNull(localDate);
        return [.. party.Where(p => !entriesOf(p.Id).Any(e =>
            e.Kind == DiaryKind.Meal
            && string.Equals(e.RecipeId, recipeId, StringComparison.Ordinal)
            && localDate(e.At) == day))];
    }
}
