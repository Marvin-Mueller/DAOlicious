namespace DAOlicious.Data;

/// <summary>What planning the rest of a cooking put into the week plan.</summary>
/// <param name="Eaten">The meal that eats the rest.</param>
/// <param name="Added">Every new entry: that meal, and the cooked dish itself when it was not planned.</param>
/// <param name="CookedId">The planned dish that counts as cooked from now on, so it is not bought again for the rest; null when none has to be marked.</param>
public sealed record PlannedLeftovers(PlannedMeal Eaten, IReadOnlyList<PlannedMeal> Added, string? CookedId = null);

/// <summary>
/// The rest of a dish that was just cooked (docs/features/after-cooking.md): it is eaten at the
/// next day's first free lunch or dinner, cooked in today's meal like any batch
/// (<see cref="CookOnce"/>). Only the next day, so no storage time has to be guessed. Pure rules.
/// </summary>
public static class CookedLeftovers
{
    private static readonly MealSlot[] Slots = [MealSlot.Lunch, MealSlot.Dinner];

    /// <summary>The meal a dish finished at this local time was cooked for.</summary>
    public static MealSlot SlotAt(TimeOnly time) => time.Hour switch
    {
        // The day ends with the night (the caller moves the date), not at midnight.
        >= 4 and < 11 => MealSlot.Breakfast,
        >= 11 and < 16 => MealSlot.Lunch,
        _ => MealSlot.Dinner,
    };

    /// <summary>
    /// Plans the rest of <paramref name="cooked"/> (its day, meal, recipe and party) for the next
    /// day; null only when that day has no free lunch or dinner. The dish standing in it already takes
    /// just the meal it stands in: portions beyond that meal are eaten at the other one.
    /// The rest is for the party of <paramref name="cooked"/>, also when the plan named other people.
    /// </summary>
    /// <param name="plan">The whole plan.</param>
    /// <param name="cooked">What was cooked, as a meal of its day.</param>
    /// <param name="newId">Gives an id for a new entry.</param>
    /// <param name="isOver">Whether a meal of the next day has passed already: the answer can arrive that late.</param>
    public static PlannedLeftovers? Plan(IReadOnlyList<PlannedMeal> plan, PlannedMeal cooked, Func<string> newId, Func<MealSlot, bool>? isOver = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(cooked);
        ArgumentNullException.ThrowIfNull(newId);
        var day = cooked.Day.AddDays(1);
        var next = plan.Where(m => m.Day == day).ToList();
        var free = Slots.Where(s => isOver?.Invoke(s) != true && next.TrueForAll(m => m.Meal != s)).ToList();
        if (free.Count == 0)
        {
            return null;
        }

        var batch = BatchOf(plan, cooked.Day, cooked.Meal, cooked.RecipeId);
        List<PlannedMeal> added = batch is null ? [cooked with { Id = newId(), Cooked = true }] : [];
        var source = batch ?? added[0];
        var eaten = new PlannedMeal(newId(), day, free[0], source.RecipeId, source.RecipeTitle, cooked.AudienceKey, CookedIn: source.Id);
        return new PlannedLeftovers(eaten, [.. added, eaten], batch is { Cooked: false } ? batch.Id : null);
    }

    /// <summary>
    /// The later meals the plan already feeds from what was cooked at this day and meal, in order: portions
    /// left for them have their place.
    /// </summary>
    public static IReadOnlyList<PlannedMeal> Waiting(IReadOnlyList<PlannedMeal> plan, DateOnly day, MealSlot meal, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (BatchOf(plan, day, meal, recipeId) is not { } batch)
        {
            return [];
        }

        var cooked = batch with { Day = day, Meal = meal };
        var from = CookOnce.IsBefore(batch, cooked) ? cooked : batch;
        var cookedIn = CookOnce.CookedIn(plan);
        return [.. plan
            .Where(m => cookedIn.GetValueOrDefault(m.Id)?.Id == batch.Id && CookOnce.IsBefore(from, m))
            .OrderBy(m => m.Day).ThenBy(m => m.Meal)];
    }

    /// <summary>What was bought and cooked for the dish of that day: for a dish planned as a rest itself, the one it eats from.</summary>
    public static PlannedMeal? BatchOf(IReadOnlyList<PlannedMeal> plan, DateOnly day, MealSlot slot, string recipeId) =>
        Of(plan, day, slot, recipeId) is { } meal ? CookOnce.CookedIn(plan).GetValueOrDefault(meal.Id) ?? meal : null;

    /// <summary>
    /// The meal of the day this dish was cooked for, if it was planned: the one it was finished at, else the next
    /// one (cooked ahead of time), else the last one (cooked late).
    /// </summary>
    public static PlannedMeal? Of(IEnumerable<PlannedMeal> plan, DateOnly day, MealSlot slot, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var meals = plan.Where(m => m.Day == day && m.RecipeId == recipeId && !m.FromFreezer).OrderBy(m => m.Meal).ToList();
        return meals.Find(m => m.Meal >= slot) ?? meals.LastOrDefault();
    }

    /// <summary>
    /// The plan without the entries <paramref name="added"/> for a rest, wherever they were moved since,
    /// and with the freezer mark of <paramref name="frozenId"/> and the cooked mark of
    /// <paramref name="cookedId"/> open again. A dish written in as cooked stays while another meal eats from it.
    /// </summary>
    public static IReadOnlyList<PlannedMeal> TakeBack(IReadOnlyList<PlannedMeal> plan, IReadOnlyCollection<string> added, string? frozenId, string? cookedId = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(added);
        var eaten = plan.Where(m => added.Contains(m.Id) && m.CookedIn is not null).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        var rest = plan.Where(m => !eaten.Contains(m.Id)).ToList();
        return [.. rest
            .Where(m => !(added.Contains(m.Id) && m.Cooked && rest.TrueForAll(o => o.CookedIn != m.Id)))
            .Select(m => m.Id == frozenId ? m with { FreezerDone = false } : m)
            .Select(m => m.Id == cookedId ? m with { Cooked = false } : m)];
    }
}
