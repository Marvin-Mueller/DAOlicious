using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Guests;

/// <summary>One dish of an evening that goes and the dish that takes its course.</summary>
/// <param name="Goes">The planned dish that is Red for the table now.</param>
/// <param name="Comes">The best dish of the same course for the table.</param>
public sealed record MenuExchange(PlannedMeal Goes, RecipeListItem Comes);

/// <summary>
/// The menu of an evening looked at again after a guest answered (docs/plans/evening.md, "The menu
/// stays right"). Pure runtime logic over the list already evaluated for the table, like
/// <see cref="GuestMenu"/>: no scoring, no network, the same plan and answers give the same exchanges.
/// </summary>
public static class EveningMenu
{
    /// <summary>
    /// The dishes to exchange: each dish the app chose itself that is Red for the table, with the
    /// dish <see cref="GuestMenu.Suggest"/> picks for its course once it is gone. A course without
    /// a suitable dish is left as it is, so nothing is taken away without something to put there.
    /// </summary>
    /// <param name="evaluated">The recipe list, evaluated for the whole table, Red included.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="chosen">Ids of the planned dishes the app chose (<see cref="Occasion.Chosen"/>).</param>
    /// <param name="day">Day of the meal.</param>
    /// <param name="meal">Its slot.</param>
    public static IReadOnlyList<MenuExchange> Refit(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        IReadOnlyCollection<string> chosen,
        DateOnly day,
        MealSlot meal)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(chosen);

        var byId = evaluated.ToDictionary(r => r.Id, StringComparer.Ordinal);
        List<(PlannedMeal Dish, MenuCourse Course)> red = [.. plan
            .Where(m => m.Day == day && m.Meal == meal && chosen.Contains(m.Id) && !m.Cooked
                && byId.GetValueOrDefault(m.RecipeId) is { Verdict: Verdict.Red })
            .Select(m => (m, GuestMenu.CourseOf(RecipeTags.Effective(byId[m.RecipeId].Tags, extras.GetValueOrDefault(m.RecipeId)))))];
        if (red.Count == 0)
        {
            return [];
        }

        var going = red.Select(r => r.Dish.Id).ToHashSet(StringComparer.Ordinal);
        var open = GuestMenu.Suggest(evaluated, extras, [.. plan.Where(m => !going.Contains(m.Id))], day, meal).Dishes.ToList();
        var exchanges = new List<MenuExchange>();
        foreach (var (dish, course) in red)
        {
            var index = open.FindIndex(d => d.Course == course);
            if (index >= 0)
            {
                exchanges.Add(new(dish, open[index].Recipe));
                open.RemoveAt(index);
            }
        }

        return exchanges;
    }
}
