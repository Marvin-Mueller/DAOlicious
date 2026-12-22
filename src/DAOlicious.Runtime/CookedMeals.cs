using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>"Cooked": today's planned dish goes into the diary of everyone it was planned for, once a day.</summary>
public static class CookedMeals
{
    /// <summary>
    /// The people of <paramref name="party"/> who do not have <paramref name="meal"/> in their diary on
    /// its day yet, in party order. A dish whose recipe could not be read was logged under its title only.
    /// </summary>
    /// <param name="party">The planned meal's people whose diary may be written.</param>
    /// <param name="entriesOf">A person's diary entries.</param>
    /// <param name="meal">The planned meal.</param>
    /// <param name="localDate">Local day of a stored time.</param>
    public static IReadOnlyList<PersonProfile> Open(
        IEnumerable<PersonProfile> party,
        Func<string, IReadOnlyList<DiaryEntry>> entriesOf,
        PlannedMeal meal,
        Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(entriesOf);
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(localDate);
        var title = DiaryEntry.Clean(meal.RecipeTitle);
        return [.. party.Where(p => !entriesOf(p.Id).Any(e =>
            e.Kind == DiaryKind.Meal
            && (e.RecipeId is null ? title is not null && e.Title == title : e.RecipeId == meal.RecipeId)
            && localDate(e.At) == meal.Day))];
    }
}
