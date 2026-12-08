namespace DAOlicious.Data;

/// <summary>One day the batch sheet offers ("Wann gibt's das nochmal?").</summary>
/// <param name="Day">The day.</param>
/// <param name="Ticked">Eats from this batch now, or holds the same dish cooked fresh.</param>
/// <param name="Full">The day is full and has no meal of the dish: it cannot be ticked.</param>
/// <param name="OtherBatch">The dish is there, but cooked as or in another batch: it cannot be ticked.</param>
public sealed record BatchDay(DateOnly Day, bool Ticked, bool Full, bool OtherBatch = false)
{
    /// <summary>Whether the chip can be ticked.</summary>
    public bool Open => !Full && !OtherBatch;
}

/// <summary>
/// Meal prep in the week plan (docs/features/meal-prep.md, wish 24b): one meal is cooked as a batch, later days
/// and freezer portions eat from it. Pure rules over the stored plan: which days the sheet
/// offers, and how saving the sheet changes the plan. The relation itself is read by
/// <see cref="CookOnce"/>.
/// </summary>
public static class MealPrep
{
    /// <summary>Days after the cooking day the sheet offers.</summary>
    public const int DaysAhead = 7;

    /// <summary>Most freezer portions for one batch.</summary>
    public const int MaxFreezerPortions = 12;

    /// <summary>Whether <paramref name="meal"/> can be cooked as a batch: it is cooked itself (not in another meal, not from the freezer) and not in the past.</summary>
    public static bool CanCookAhead(PlannedMeal meal, IReadOnlyDictionary<string, PlannedMeal> cookedIn, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(cookedIn);
        return meal.Day >= today && !meal.FromFreezer && !cookedIn.ContainsKey(meal.Id);
    }

    /// <summary>
    /// The days after <paramref name="batch"/> the sheet offers (up to <see cref="DaysAhead"/>,
    /// never past <paramref name="lastDay"/>, the end of the planning horizon), each ticked when
    /// a meal of the same dish there can eat from this batch (already does, or is cooked fresh),
    /// full when it holds <see cref="MealPlan.MaxPerDay"/> other meals, and blocked when the dish
    /// there belongs to another batch.
    /// </summary>
    public static IReadOnlyList<BatchDay> Days(PlannedMeal batch, IEnumerable<PlannedMeal> plan, DateOnly lastDay)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(plan);

        var meals = plan.ToList();
        var joins = Joiner(batch, meals);
        return [.. Offered(batch, lastDay).Select(day =>
        {
            var onDay = meals.Where(m => m.Day == day).ToList();
            var ticked = onDay.Any(joins);
            var other = !ticked && onDay.Any(m => m.RecipeId == batch.RecipeId);
            return new BatchDay(day, ticked, !ticked && !other && onDay.Count >= MealPlan.MaxPerDay, other);
        })];
    }

    /// <summary>
    /// Saves the batch sheet: every ticked day eats from <paramref name="batchId"/> (a meal of
    /// the dish already there is linked, otherwise one is planned in the batch's slot for its
    /// party), offered days no longer ticked cook fresh again (their meal stays planned), and
    /// the batch keeps <paramref name="freezerPortions"/> extra portions. Days outside the
    /// offered range, full days, days whose dish belongs to another batch and a batch that is
    /// itself cooked in another meal are left alone.
    /// </summary>
    /// <returns>A new list: the changed plan, or a copy of it when the batch is unknown or in the past.</returns>
    public static IReadOnlyList<PlannedMeal> Save(
        IReadOnlyList<PlannedMeal> plan, string? batchId, IEnumerable<DateOnly> days, int freezerPortions, DateOnly today, DateOnly lastDay, Func<string> newId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(newId);

        var all = plan.ToList();
        var batch = all.FirstOrDefault(m => m.Id == batchId);
        var cookedIn = CookOnce.CookedIn(all);
        if (batch is null || !CanCookAhead(batch, cookedIn, today))
        {
            return all;
        }

        var offered = Offered(batch, lastDay).ToHashSet();
        var wanted = days.Where(offered.Contains).ToHashSet();
        var joins = Joiner(batch, all);
        for (var i = 0; i < all.Count; i++)
        {
            var meal = all[i];
            if (meal.Id == batch.Id)
            {
                all[i] = meal with { FreezerPortions = Math.Clamp(freezerPortions, 0, MaxFreezerPortions) };
            }
            else if (cookedIn.TryGetValue(meal.Id, out var source) && source.Id == batch.Id
                && offered.Contains(meal.Day) && !wanted.Contains(meal.Day))
            {
                all[i] = CookFresh(meal);
            }
        }

        foreach (var day in wanted.Order())
        {
            var index = all.FindIndex(m => m.Day == day && joins(m));
            if (index >= 0)
            {
                all[index] = all[index] with { CookedIn = batch.Id, Leftovers = false, FromFreezer = false };
            }
            else if (!all.Any(m => m.Day == day && m.RecipeId == batch.RecipeId) && all.Count(m => m.Day == day) < MealPlan.MaxPerDay)
            {
                all.Add(new PlannedMeal(newId(), day, batch.Meal, batch.RecipeId, batch.RecipeTitle, batch.AudienceKey, CookedIn: batch.Id));
            }
        }

        return all;
    }

    /// <summary>The days after the batch the sheet offers, within the planning horizon.</summary>
    private static IEnumerable<DateOnly> Offered(PlannedMeal batch, DateOnly lastDay) =>
        Enumerable.Range(1, DaysAhead).Select(batch.Day.AddDays).Where(d => d <= lastDay);

    /// <summary>
    /// Which meals can eat from <paramref name="batch"/>: the same dish, and either cooked in this
    /// batch already or cooked fresh without being a batch of its own (later meals or freezer portions).
    /// </summary>
    private static Func<PlannedMeal, bool> Joiner(PlannedMeal batch, IReadOnlyList<PlannedMeal> plan)
    {
        var cookedIn = CookOnce.CookedIn(plan);
        var batches = cookedIn.Values.Select(m => m.Id)
            .Concat(plan.Where(m => m.FreezerPortions > 0 && !cookedIn.ContainsKey(m.Id)).Select(m => m.Id))
            .ToHashSet(StringComparer.Ordinal);
        return m => m.Id != batch.Id && m.RecipeId == batch.RecipeId
            && (cookedIn.TryGetValue(m.Id, out var source) ? source.Id == batch.Id : !batches.Contains(m.Id));
    }

    /// <summary>A meal cooked in another one cooks fresh again (clears the link and the older leftovers mark).</summary>
    public static PlannedMeal CookFresh(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal with { CookedIn = null, Leftovers = false };
    }
}
