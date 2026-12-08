namespace DAOlicious.Data;

/// <summary>A meal that is cooked, together with the leftover meals it also feeds.</summary>
/// <param name="Meal">The meal cooked on its day.</param>
/// <param name="Leftovers">Later meals eaten as its leftovers (may lie outside the shown range).</param>
public sealed record Cooking(PlannedMeal Meal, IReadOnlyList<PlannedMeal> Leftovers);

/// <summary>
/// "Cook once, eat twice" in the week plan: a meal marked <see cref="PlannedMeal.Leftovers"/>
/// whose recipe is planned the day before is eaten from that cooking. Its amounts are bought
/// and cooked with the day before instead of a second time. Pure runtime rule over the stored
/// plan (ADR 0001); a mark without the same dish the day before (removed since) counts as a
/// normal meal.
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
    /// Leftover meals of the plan (by id) mapped to the meal that is cooked for them. A run of
    /// leftovers over several days leads back to the first cooked day; with the dish planned
    /// twice the day before, the later meal of that day counts.
    /// </summary>
    public static IReadOnlyDictionary<string, PlannedMeal> CookedIn(IEnumerable<PlannedMeal> plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var meals = plan.ToList();
        var byRecipeDay = meals.ToLookup(m => (m.RecipeId, m.Day));
        PlannedMeal? DayBefore(PlannedMeal m)
        {
            return byRecipeDay[(m.RecipeId, m.Day.AddDays(-1))].OrderByDescending(e => e.Meal).FirstOrDefault();
        }

        var cookedIn = new Dictionary<string, PlannedMeal>(StringComparer.Ordinal);
        foreach (var meal in meals.Where(m => m.Leftovers))
        {
            // Days strictly decrease, so the walk back always ends.
            var source = DayBefore(meal);
            while (source is { Leftovers: true } && DayBefore(source) is { } earlier)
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

    /// <summary>
    /// The meals of <paramref name="shown"/> that are actually cooked, each with the leftover
    /// meals of the whole <paramref name="plan"/> it feeds. Leftover meals themselves are left
    /// out: they are bought with their cooking day, or were bought already when that day is
    /// not shown (in the past or in the week before).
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
            .Where(m => !cookedIn.ContainsKey(m.Id))
            .Select(m => new Cooking(m, fed.TryGetValue(m.Id, out var leftovers) ? leftovers : []))];
    }
}
