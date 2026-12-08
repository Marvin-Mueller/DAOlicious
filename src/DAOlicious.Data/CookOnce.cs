namespace DAOlicious.Data;

/// <summary>A meal that is cooked, together with the later meals it also feeds.</summary>
/// <param name="Meal">The meal cooked on its day.</param>
/// <param name="Leftovers">Later meals cooked in it (may lie outside the shown range).</param>
public sealed record Cooking(PlannedMeal Meal, IReadOnlyList<PlannedMeal> Leftovers)
{
    /// <summary>Whether more is cooked than this meal's own party eats: later meals or freezer portions.</summary>
    public bool IsBatch => Leftovers.Count > 0 || Meal.FreezerPortions > 0;
}

/// <summary>
/// "Cook once, eat several times" in the week plan (docs/features/meal-prep.md): a meal cooked in an earlier meal
/// of the same dish (<see cref="PlannedMeal.CookedIn"/>, or the older <see cref="PlannedMeal.Leftovers"/>
/// mark for the day before) eats from that batch. Its amounts are bought and cooked with the
/// batch instead of a second time. Pure runtime rule over the stored plan (ADR 0001); a link to
/// a removed or later meal, or a mark without the same dish the day before, counts as a normal meal.
/// </summary>
public static class CookOnce
{
    /// <summary>Whether <paramref name="meal"/> can be planned as leftovers: the same recipe is planned the day before.</summary>
    public static bool CanBeLeftovers(PlannedMeal meal, IEnumerable<PlannedMeal> plan)
    {
        ArgumentNullException.ThrowIfNull(meal);
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Any(m => m.RecipeId == meal.RecipeId && m.Day == meal.Day.AddDays(-1));
    }

    /// <summary>
    /// Meals of the plan that are cooked in another one (by id), mapped to the meal that is
    /// actually cooked for them. A chain (Thursday in Wednesday in Tuesday) leads back to the
    /// first cooked meal. An explicit <see cref="PlannedMeal.CookedIn"/> wins over the leftovers
    /// mark; for the mark with the dish planned twice the day before, the later meal of that day counts.
    /// </summary>
    public static IReadOnlyDictionary<string, PlannedMeal> CookedIn(IEnumerable<PlannedMeal> plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var meals = plan.ToList();
        var byId = meals.GroupBy(m => m.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var byRecipeDay = meals.ToLookup(m => (m.RecipeId, m.Day));
        PlannedMeal? Direct(PlannedMeal m)
        {
            return m switch
            {
                { FromFreezer: true } => null,
                { CookedIn: { } id } => byId.TryGetValue(id, out var batch) && !batch.FromFreezer && batch.RecipeId == m.RecipeId && IsBefore(batch, m) ? batch : null,
                { Leftovers: true } => byRecipeDay[(m.RecipeId, m.Day.AddDays(-1))].Where(e => !e.FromFreezer).OrderByDescending(e => e.Meal).FirstOrDefault(),
                _ => null,
            };
        }

        var cookedIn = new Dictionary<string, PlannedMeal>(StringComparer.Ordinal);
        foreach (var meal in meals)
        {
            // Each step goes to a strictly earlier meal, so the walk back always ends.
            var source = Direct(meal);
            while (source is not null && Direct(source) is { } earlier)
            {
                source = earlier;
            }

            if (source is not null)
            {
                cookedIn[meal.Id] = source;
            }
        }

        return cookedIn;
    }

    /// <summary>Whether <paramref name="first"/> comes before <paramref name="second"/> in the plan (day, then meal).</summary>
    public static bool IsBefore(PlannedMeal first, PlannedMeal second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return first.Day < second.Day || (first.Day == second.Day && first.Meal < second.Meal);
    }

    /// <summary>
    /// The meals of <paramref name="shown"/> that are actually cooked, each with the leftover
    /// meals of the whole <paramref name="plan"/> it feeds. Leftover meals themselves are left
    /// out: they are bought with their cooking day, or were bought already when that day is
    /// not shown (in the past or in the week before). Meals eaten from the freezer are not
    /// cooked at all.
    /// </summary>
    public static IReadOnlyList<Cooking> Cookings(IEnumerable<PlannedMeal> shown, IEnumerable<PlannedMeal> plan)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(plan);

        var meals = plan.ToList();
        var cookedIn = CookedIn(meals);
        var fed = cookedIn.Values.DistinctBy(m => m.Id).ToDictionary(
            m => m.Id,
            m => (IReadOnlyList<PlannedMeal>)[.. meals.Where(l => cookedIn.TryGetValue(l.Id, out var s) && s.Id == m.Id).OrderBy(l => l.Day).ThenBy(l => l.Meal)],
            StringComparer.Ordinal);
        return [.. shown
            .Where(m => !m.FromFreezer && !cookedIn.ContainsKey(m.Id))
            .Select(m => new Cooking(m, fed.TryGetValue(m.Id, out var leftovers) ? leftovers : []))];
    }
}
