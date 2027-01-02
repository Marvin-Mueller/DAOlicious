using DAOlicious.Data;

namespace DAOlicious.Web.Planning;

/// <summary>
/// "Fill the week" within the household's weekly budget (docs/features/budget.md
/// point 8). Pure: the costs come from the household's own paid prices, worked out by the
/// caller; nothing here estimates a price.
/// </summary>
/// <param name="Budget">The weekly budget (<see cref="PlanSettings.WeeklyBudget"/>).</param>
/// <param name="Planned">What shopping for the meals already planned from today costs (known prices only).</param>
/// <param name="CostOf">A candidate's shopping cost for whoever eats on an evening; null when too few of its items have a price.</param>
public sealed record WeekFillBudget(decimal Budget, decimal Planned, Func<RecipeListItem, DateOnly, decimal?> CostOf)
{
    /// <summary>
    /// The candidates' costs on an evening: known ones as they are, unknown ones as the median of the known
    /// ones, so a recipe is never preferred for missing prices. Without any known cost every
    /// candidate counts 0 (the order stays as without a budget, and the fill never stops).
    /// </summary>
    internal Dictionary<string, decimal> Costs(IEnumerable<RecipeListItem> candidates, DateOnly day)
    {
        var known = candidates
            .DistinctBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => (r.Id, Cost: CostOf(r, day)))
            .ToList();
        var median = Median([.. known.Where(k => k.Cost is not null).Select(k => k.Cost!.Value)]);
        return known.ToDictionary(k => k.Id, k => k.Cost ?? median, StringComparer.Ordinal);
    }

    /// <summary>The median of <paramref name="values"/>; 0 when there is none.</summary>
    internal static decimal Median(IReadOnlyList<decimal> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}

/// <summary>What "Fill the week" planned, and whether it stopped at the budget with evenings left open.</summary>
public sealed record WeekFillResult(IReadOnlyList<(DateOnly Day, RecipeListItem Recipe)> Picks, bool StoppedAtBudget);
