namespace DAOlicious.Data;

/// <summary>Meal of a day in the week plan.</summary>
public enum MealSlot
{
    /// <summary>Morning.</summary>
    Breakfast = 0,

    /// <summary>Midday.</summary>
    Lunch = 1,

    /// <summary>Evening.</summary>
    Dinner = 2,
}

/// <summary>
/// One recipe planned for a day and meal. The party is stored as the "Today for" selection
/// key it was planned for (a group id, comma-separated person ids or "alle"), so the week
/// shows the traffic light for exactly the people at that table (ADR 0006). Only the key is
/// stored; the verdict is computed when the week is shown (ADR 0001).
/// </summary>
/// <param name="Id">Stable id of the entry.</param>
/// <param name="Day">Day of the meal (household's local date).</param>
/// <param name="Meal">Breakfast, lunch or dinner.</param>
/// <param name="RecipeId">Planned recipe.</param>
/// <param name="RecipeTitle">Title when planned; shown when the recipe was deleted since.</param>
/// <param name="AudienceKey">"Today for" selection key of the party.</param>
/// <param name="Leftovers">
/// Eaten as leftovers of the same dish the day before ("cook once, eat twice", <see cref="CookOnce"/>):
/// nothing is bought for it, the day before is cooked for both meals. Older mark, still read;
/// new writes use <paramref name="CookedIn"/> (ADR 0042).
/// </param>
/// <param name="CookedIn">
/// Id of an earlier meal with the same dish this meal is cooked in (meal prep, ADR 0042): it eats
/// from that batch and buys nothing. Wins over <paramref name="Leftovers"/>; a link to a removed
/// or later meal counts as a normal meal.
/// </param>
/// <param name="FreezerPortions">Extra portions cooked with this meal for the freezer, without a day.</param>
/// <param name="FromFreezer">
/// Eaten from portions in the freezer (wish 24c, ADR 0042 point 5): nothing is cooked or bought for it.
/// </param>
/// <param name="FreezerDone">
/// The freezer step of this meal happened: its <paramref name="FreezerPortions"/> went into the
/// freezer, or the portions of a <paramref name="FromFreezer"/> meal were taken out.
/// </param>
public sealed record PlannedMeal(
    string Id,
    DateOnly Day,
    MealSlot Meal,
    string RecipeId,
    string RecipeTitle,
    string AudienceKey,
    bool Leftovers = false,
    string? CookedIn = null,
    int FreezerPortions = 0,
    bool FromFreezer = false,
    bool FreezerDone = false);

/// <summary>A recipe of the plan together with the people it is cooked for.</summary>
/// <param name="Recipe">The stored recipe.</param>
/// <param name="People">The party of that meal.</param>
/// <param name="Portions">
/// Portions to cook when more than the party eats from it (leftovers for later days,
/// <see cref="CookOnce"/>); null means one per person.
/// </param>
/// <param name="Meals">
/// Meals this cooking feeds (itself plus its leftovers). Without a known number of servings
/// the recipe is bought once per meal, as when it is planned twice.
/// </param>
/// <param name="Day">Cooking day, if known (marks lines to buy fresh, <see cref="ShoppingEntry.FreshOn"/>).</param>
public sealed record PlannedCooking(
    RecipeDetail Recipe, IReadOnlyList<ShoppingPerson> People, int? Portions = null, int Meals = 1, DateOnly? Day = null)
{
    /// <summary>Portions bought and cooked for this meal.</summary>
    public int Headcount => Portions ?? People.Count;
}

/// <summary>
/// Pure week-plan logic on the runtime path: weeks start on Monday, and planned meals turn
/// into shopping entries with the same rule as a single recipe (<see cref="ShoppingList.FromRecipe"/>):
/// stored flags compared with each meal's party, substitute instead of original.
/// </summary>
public static class MealPlan
{
    /// <summary>Most entries kept per day (three meals with a few dishes each).</summary>
    public const int MaxPerDay = 9;

    /// <summary>The Monday of the week that contains <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day)
    {
        var offset = ((int)day.DayOfWeek + 6) % 7;
        return day.AddDays(-offset);
    }

    /// <summary>The seven days of the week starting at <paramref name="weekStart"/>.</summary>
    public static IReadOnlyList<DateOnly> Days(DateOnly weekStart) =>
        [.. Enumerable.Range(0, 7).Select(weekStart.AddDays)];

    /// <summary>Entries of one week, ordered by day and meal.</summary>
    public static IReadOnlyList<PlannedMeal> InWeek(IEnumerable<PlannedMeal> entries, DateOnly weekStart)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var end = weekStart.AddDays(7);
        return [.. entries
            .Where(e => e.Day >= weekStart && e.Day < end)
            .OrderBy(e => e.Day)
            .ThenBy(e => e.Meal)];
    }

    /// <summary>
    /// Shopping entries per recipe for the given meals. A recipe planned twice is bought
    /// twice: its entries appear once per meal, so <see cref="ShoppingList.Merge"/> adds the
    /// amounts up. Each meal is swapped for its own party and scaled to its head count
    /// (<see cref="Portions"/>); <paramref name="servingsOf"/> gives the household's own number
    /// of portions for a recipe, if set.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<ShoppingEntry>> ShoppingEntries(
        IEnumerable<PlannedCooking> meals,
        Func<string> newId,
        Func<string, int?>? servingsOf = null)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(newId);

        var planned = meals.ToList();
        var byRecipe = new Dictionary<string, List<ShoppingEntry>>(StringComparer.Ordinal);
        foreach (var meal in planned)
        {
            if (!byRecipe.TryGetValue(meal.Recipe.Id, out var list))
            {
                list = [];
                byRecipe[meal.Recipe.Id] = list;
            }

            var entries = ShoppingList.FromRecipe(meal.Recipe, meal.People, newId, meal.Headcount, servingsOf?.Invoke(meal.Recipe.Id), meal.Day);
            list.AddRange(entries);
            // Not scaled (servings unknown): one whole recipe per meal it feeds.
            for (var extra = 1; extra < meal.Meals && entries.Any(e => e.Portions is null); extra++)
            {
                list.AddRange(ShoppingList.FromRecipe(meal.Recipe, meal.People, newId, meal.Headcount, servingsOf?.Invoke(meal.Recipe.Id), meal.Day));
            }
        }

        // A recipe planned twice is bought for both meals: "for 4 people", not "for 2".
        return byRecipe.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<ShoppingEntry>)TotalPortions(
                kv.Value, planned.Where(m => m.Recipe.Id == kv.Key).Sum(m => m.Headcount)),
            StringComparer.Ordinal);
    }

    private static List<ShoppingEntry> TotalPortions(List<ShoppingEntry> entries, int total) =>
        entries.Any(e => e.Portions is null) ? entries : [.. entries.Select(e => e with { Portions = total })];
}
