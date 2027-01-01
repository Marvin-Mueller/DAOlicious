using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// "Another dish" for one planned meal (docs/features/week-fill.md): the next fitting dinner in the
/// week's own order, so swapping again brings yet another one and comes round in the end. Pure
/// runtime logic over the evaluated list, like <see cref="WeekFill"/>.
/// </summary>
public static class WeekSwap
{
    /// <summary>
    /// Whether the meal can be exchanged: a lunch or dinner from today on that is cooked for itself and not cooked yet.
    /// A dish other days or the freezer live on stays, and so does a side or a dessert, which no
    /// dinner can stand in for. An occasion's courses belong together (docs/features/occasions.md).
    /// </summary>
    /// <param name="meal">The planned meal.</param>
    /// <param name="cookedIn">Which meals eat from which cooking (<see cref="CookOnce.CookedIn"/>).</param>
    /// <param name="occasions">The household's occasions.</param>
    /// <param name="tags">Categories of the planned recipe.</param>
    /// <param name="today">Household's today.</param>
    public static bool CanSwap(PlannedMeal meal, IReadOnlyDictionary<string, PlannedMeal> cookedIn, IReadOnlyList<Occasion> occasions, IReadOnlyList<string> tags, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(cookedIn);
        ArgumentNullException.ThrowIfNull(occasions);
        return meal.Day >= today
            && meal.Meal != MealSlot.Breakfast
            && meal is { FromFreezer: false, FreezerPortions: 0, Cooked: false }
            && !cookedIn.ContainsKey(meal.Id)
            && cookedIn.Values.All(m => m.Id != meal.Id)
            && occasions.All(o => o.Day != meal.Day || o.Meal != meal.Meal)
            && WeekFill.Rank(tags) is not null;
    }

    /// <summary>The dish to take instead, or null when nothing else fits.</summary>
    /// <param name="evaluated">The recipe list, evaluated for the meal's party (deleted ones left out).</param>
    /// <param name="planned">Planned recipes outside <paramref name="evaluated"/>, for variety.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="meal">The meal to exchange.</param>
    /// <param name="mode">Which recipes may be picked for the party.</param>
    /// <param name="taste">What the evening wishes among dishes of the same category and verdict; null = nothing known.</param>
    public static RecipeListItem? Next(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyList<RecipeListItem> planned,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        PlannedMeal meal,
        WeekFillMode mode,
        WeekFillTaste? taste = null)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(mode);

        // Without the meal itself its dish keeps its place in the order: the next one follows it.
        List<PlannedMeal> others = [.. plan.Where(m => m.Id != meal.Id)];
        var order = WeekFill.Candidates(evaluated, extras, others, MealPlan.WeekStart(meal.Day), mode)
            .OrderBy(c => c.Rank)
            .ThenBy(c => c.Recipe.PickOrder)
            .ThenBy(c => taste?.Wish(c.Recipe, meal.Day) ?? TasteStep.Open)
            .ToList();
        var at = order.FindIndex(c => c.Recipe.Id == meal.RecipeId);
        var following = order.Skip(at + 1).Concat(order.Take(Math.Max(at, 0))).ToList();
        var around = WeekFill.MainsByDay(evaluated, planned, others, meal.Day.AddDays(-1), meal.Day.AddDays(1)).Values.SelectMany(m => m).ToList();
        return following.Find(c => !c.Mains.Overlaps(around)).Recipe ?? following.FirstOrDefault().Recipe;
    }
}
