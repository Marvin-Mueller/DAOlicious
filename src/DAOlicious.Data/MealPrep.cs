namespace DAOlicious.Data;

/// <summary>One day the batch sheet offers ("Wann gibt's das nochmal?").</summary>
/// <param name="Day">The day.</param>
/// <param name="Ticked">Eats from this batch now, or holds the same dish.</param>
/// <param name="Full">The day is full and has no meal of the dish: it cannot be ticked.</param>
public sealed record BatchDay(DateOnly Day, bool Ticked, bool Full);

/// <summary>
/// Meal prep in the week plan (ADR 0042, wish 24b): one meal is cooked as a batch, later days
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
    /// The days after <paramref name="batch"/> the sheet offers, each ticked when a meal of the
    /// same dish is planned there (cooked in this batch or not yet), full when it holds
    /// <see cref="MealPlan.MaxPerDay"/> other meals.
    /// </summary>
    public static IReadOnlyList<BatchDay> Days(PlannedMeal batch, IEnumerable<PlannedMeal> plan)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(plan);

        var meals = plan.ToList();
        return [.. Enumerable.Range(1, DaysAhead).Select(offset =>
        {
            var day = batch.Day.AddDays(offset);
            var onDay = meals.Where(m => m.Day == day).ToList();
            var ticked = onDay.Any(m => m.RecipeId == batch.RecipeId);
            return new BatchDay(day, ticked, !ticked && onDay.Count >= MealPlan.MaxPerDay);
        })];
    }

    /// <summary>
    /// Saves the batch sheet: every ticked day eats from <paramref name="batchId"/> (a meal of
    /// the dish already there is linked, otherwise one is planned in the batch's slot for its
    /// party), days no longer ticked cook fresh again (their meal stays planned), and the batch
    /// keeps <paramref name="freezerPortions"/> extra portions. Days outside the sheet's range,
    /// full days and a batch that is itself cooked in another meal are left alone.
    /// </summary>
    /// <returns>The changed plan, or the unchanged one when the batch is unknown or in the past.</returns>
    public static IReadOnlyList<PlannedMeal> Save(
        IReadOnlyList<PlannedMeal> plan, string? batchId, IEnumerable<DateOnly> days, int freezerPortions, DateOnly today, Func<string> newId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(newId);

        var all = plan.ToList();
        var batch = all.FirstOrDefault(m => m.Id == batchId);
        if (batch is null || !CanCookAhead(batch, CookOnce.CookedIn(all), today))
        {
            return plan;
        }

        var wanted = days.Where(d => d > batch.Day && d <= batch.Day.AddDays(DaysAhead)).ToHashSet();
        var cookedIn = CookOnce.CookedIn(all);
        for (var i = 0; i < all.Count; i++)
        {
            var meal = all[i];
            if (meal.Id == batch.Id)
            {
                all[i] = meal with { FreezerPortions = Math.Clamp(freezerPortions, 0, MaxFreezerPortions) };
            }
            else if (cookedIn.TryGetValue(meal.Id, out var source) && source.Id == batch.Id && !wanted.Contains(meal.Day))
            {
                all[i] = meal with { CookedIn = null, Leftovers = false };
            }
        }

        foreach (var day in wanted.Order())
        {
            var index = all.FindIndex(m => m.Day == day && m.RecipeId == batch.RecipeId);
            if (index >= 0)
            {
                all[index] = all[index] with { CookedIn = batch.Id, Leftovers = false, FromFreezer = false };
            }
            else if (all.Count(m => m.Day == day) < MealPlan.MaxPerDay)
            {
                all.Add(new PlannedMeal(newId(), day, batch.Meal, batch.RecipeId, batch.RecipeTitle, batch.AudienceKey, CookedIn: batch.Id));
            }
        }

        return all;
    }

    /// <summary>A meal cooked in another one cooks fresh again (clears the link and the older leftovers mark).</summary>
    public static PlannedMeal CookFresh(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal with { CookedIn = null, Leftovers = false };
    }
}
