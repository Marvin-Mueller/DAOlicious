using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// "Fill the week": green recipes for the evenings of the shown week that have no dinner yet.
/// Pure runtime logic over the already evaluated list (verdict from stored flags and the
/// party's settings, ADR 0001): no scoring, no network. The choice is stable for a week (same
/// plan and recipes, same suggestions) but differs from week to week.
/// </summary>
public static class WeekFill
{
    /// <summary>Categories that make a dinner on their own.</summary>
    private static readonly string[] Dinners = ["hauptgericht"];

    /// <summary>Categories that can be a light dinner when nothing better is left.</summary>
    private static readonly string[] LightDinners = ["suppe", "salat"];

    /// <summary>Days of the week that can still be planned and have no dinner yet.</summary>
    public static IReadOnlyList<DateOnly> OpenEvenings(IReadOnlyList<PlannedMeal> plan, DateOnly weekStart, DateOnly today) =>
        [.. MealPlan.Days(weekStart).Where(day =>
            MealPlanEndpoints.CanPlan(day, today)
            && plan.Count(m => m.Day == day) < MealPlan.MaxPerDay
            && !plan.Any(m => m.Day == day && m.Meal == MealSlot.Dinner))];

    /// <summary>
    /// One recipe per open evening, in day order. Only green recipes, main dishes first (then
    /// untagged ones, soups and salads; sides, desserts and the like never), none that is
    /// already planned this week or the week before, none twice. Fewer suitable recipes than
    /// evenings leave the rest open.
    /// </summary>
    /// <param name="evaluated">The recipe list, evaluated for the party (deleted ones already left out).</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="weekStart">Monday of the week to fill.</param>
    /// <param name="today">Household's today.</param>
    public static IReadOnlyList<(DateOnly Day, RecipeListItem Recipe)> Suggest(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly weekStart,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(plan);

        var recent = plan
            .Where(m => m.Day >= weekStart.AddDays(-7) && m.Day < weekStart.AddDays(7))
            .Select(m => m.RecipeId)
            .ToHashSet(StringComparer.Ordinal);
        var seed = MealPlanEndpoints.Iso(weekStart);

        var candidates = evaluated
            .Where(r => r.Verdict == Verdict.Green && !recent.Contains(r.Id))
            .Select(r => (Recipe: r, Rank: Rank(RecipeTags.Effective(r.Tags, extras.GetValueOrDefault(r.Id)))))
            .Where(c => c.Rank is not null)
            .OrderBy(c => c.Rank)
            .ThenBy(c => Shuffle(seed, c.Recipe.Id))
            .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
            .Select(c => c.Recipe);

        return [.. OpenEvenings(plan, weekStart, today).Zip(candidates)];
    }

    /// <summary>0 = main dish, 1 = no category, 2 = light dinner, null = not a dinner.</summary>
    private static int? Rank(IReadOnlyList<string> tags) => tags switch
    {
        [] => 1,
        _ when Dinners.Any(t => RecipeTags.Has(tags, t)) => 0,
        _ when LightDinners.Any(t => RecipeTags.Has(tags, t)) => 2,
        _ => null,
    };

    /// <summary>FNV-1a over week and id: stable across processes (string.GetHashCode is randomised per process).</summary>
    private static uint Shuffle(string seed, string id)
    {
        var hash = 2166136261u;
        foreach (var c in $"{seed}|{id}")
        {
            hash = (hash ^ c) * 16777619u;
        }

        return hash;
    }
}
