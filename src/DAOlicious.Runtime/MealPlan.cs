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
/// new writes use <paramref name="CookedIn"/> (docs/features/meal-prep.md).
/// </param>
/// <param name="CookedIn">
/// Id of an earlier meal with the same dish this meal is cooked in (meal prep, docs/features/meal-prep.md): it eats
/// from that batch and buys nothing. Wins over <paramref name="Leftovers"/>; a link to a removed
/// or later meal counts as a normal meal.
/// </param>
/// <param name="FreezerPortions">Extra portions cooked with this meal for the freezer, without a day.</param>
/// <param name="FromFreezer">
/// Eaten from portions in the freezer (docs/features/meal-prep.md point 5): nothing is cooked or bought for it.
/// </param>
/// <param name="FreezerDone">
/// The freezer step of this meal happened: its <paramref name="FreezerPortions"/> went into the
/// freezer, or the portions of a <paramref name="FromFreezer"/> meal were taken out.
/// </param>
/// <param name="Cooked">
/// Already cooked, and a later meal eats what was left of it (docs/features/after-cooking.md):
/// nothing is bought or cooked for it any more.
/// </param>
/// <param name="SwappedAway">
/// Recipes exchanged for another dish on this meal in the round that runs, the latest last: a light sign for the
/// learned taste (docs/features/learned-taste.md). Goes with the meal, null when there are none.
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
    bool FreezerDone = false,
    bool Cooked = false,
    IReadOnlyList<string>? SwappedAway = null);

/// <summary>A recipe of the plan together with the people it is cooked for.</summary>
/// <param name="Recipe">The stored recipe.</param>
/// <param name="People">The party of that meal.</param>
/// <param name="Portions">
/// Portions eaten from this cooking: the party's portions (children count part of a portion by
/// their age band, docs/features/kids.md) plus leftovers for later days and the freezer (<see cref="CookOnce"/>);
/// null means one per person.
/// </param>
/// <param name="Meals">
/// Meals this cooking feeds (itself plus its leftovers). Without a known number of servings
/// the recipe is bought once per meal, as when it is planned twice.
/// </param>
/// <param name="Day">Cooking day, if known (marks lines to buy fresh, <see cref="ShoppingEntry.FreshOn"/>).</param>
public sealed record PlannedCooking(
    RecipeDetail Recipe, IReadOnlyList<ShoppingPerson> People, double? Portions = null, int Meals = 1, DateOnly? Day = null)
{
    /// <summary>Whole portions bought and cooked for this meal: <see cref="Portions"/> rounded up, like a single recipe.</summary>
    public int Headcount => DAOlicious.Data.Portions.ToBuy(Portions ?? People.Count);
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

    /// <summary>
    /// Moves a planned dish to another day and meal; party and leftovers mark go with it
    /// (whether the mark still counts is decided when the plan is read, <see cref="CookOnce"/>).
    /// The same dish already planned there absorbs it (the moved party wins, like planning it
    /// again); a full day refuses it. Whether the day can be planned is the caller's check.
    /// </summary>
    public static PlanMove Move(IReadOnlyList<PlannedMeal> entries, string? id, DateOnly day, MealSlot meal)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var moving = entries.FirstOrDefault(e => e.Id == id);
        if (moving is null || !Enum.IsDefined(meal))
        {
            return new PlanMove(PlanMoveResult.NotFound, entries, null);
        }

        if (moving.Day == day && moving.Meal == meal)
        {
            return new PlanMove(PlanMoveResult.Moved, entries, moving);
        }

        var same = entries.FirstOrDefault(e => e.Id != moving.Id && e.Day == day && e.Meal == meal && e.RecipeId == moving.RecipeId);
        IReadOnlyList<PlannedMeal> merged = same is null ? [] : [.. entries
            .Where(e => e.Id != moving.Id)
            .Select(e => e.Id == same.Id ? e with { AudienceKey = moving.AudienceKey } : e)];
        return (same, entries.Count(e => e.Day == day && e.Id != moving.Id) >= MaxPerDay) switch
        {
            (not null, _) => new PlanMove(PlanMoveResult.Moved, merged, moving),
            (null, true) => new PlanMove(PlanMoveResult.Full, entries, moving),
            _ => new PlanMove(PlanMoveResult.Moved, [.. entries.Select(e => e.Id == moving.Id ? e with { Day = day, Meal = meal, Cooked = e.Cooked && day == e.Day } : e)], moving),
        };
    }

    /// <summary>Whether a dish still fits on a day: the day is not full, or the dish is on that meal already and only changes its party.</summary>
    public static bool HasRoom(IEnumerable<PlannedMeal> entries, DateOnly day, MealSlot meal, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var onDay = entries.Where(e => e.Day == day).ToList();
        return onDay.Count < MaxPerDay || onDay.Exists(e => e.Meal == meal && e.RecipeId == recipeId);
    }

    private static List<ShoppingEntry> TotalPortions(List<ShoppingEntry> entries, int total) =>
        entries.Any(e => e.Portions is null) ? entries : [.. entries.Select(e => e with { Portions = total })];
}

/// <summary>What happened to a dish that should move (<see cref="MealPlan.Move"/>).</summary>
public enum PlanMoveResult
{
    /// <summary>The dish is on the new day and meal (or merged into the same dish there).</summary>
    Moved = 0,

    /// <summary>The new day already holds <see cref="MealPlan.MaxPerDay"/> dishes.</summary>
    Full = 1,

    /// <summary>No such entry (removed meanwhile) or an unknown meal.</summary>
    NotFound = 2,
}

/// <summary>Result of <see cref="MealPlan.Move"/>.</summary>
/// <param name="Result">Moved, full or not found.</param>
/// <param name="Entries">The plan afterwards (unchanged unless moved).</param>
/// <param name="Before">The entry as it was before the move, if it exists.</param>
public sealed record PlanMove(PlanMoveResult Result, IReadOnlyList<PlannedMeal> Entries, PlannedMeal? Before);
