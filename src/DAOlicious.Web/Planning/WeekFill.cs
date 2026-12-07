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
    /// evenings leave the rest open. For variety, an evening skips recipes that share a main
    /// ingredient (<see cref="RecipeListItem.MainIngredients"/>) with a meal of the day before
    /// or after; only when every remaining recipe does, the best of them is taken anyway.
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
            .Select(c => c.Recipe)
            .ToList();

        // Main ingredients per day around the week, from what is planned already.
        var mains = evaluated
            .GroupBy(r => r.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => MainsOf(g.First()), StringComparer.Ordinal);
        var byDay = plan
            .Where(m => m.Day >= weekStart.AddDays(-1) && m.Day <= weekStart.AddDays(7))
            .GroupBy(m => m.Day)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(m => mains.GetValueOrDefault(m.RecipeId) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase));

        var picks = new List<(DateOnly Day, RecipeListItem Recipe)>();
        foreach (var day in OpenEvenings(plan, weekStart, today))
        {
            if (candidates.Count == 0)
            {
                break;
            }

            HashSet<string> neighbours = [with(StringComparer.OrdinalIgnoreCase), .. byDay.GetValueOrDefault(day.AddDays(-1)) ?? [], .. byDay.GetValueOrDefault(day.AddDays(1)) ?? []];
            var pick = candidates.FirstOrDefault(r => !MainsOf(r).Overlaps(neighbours)) ?? candidates[0];
            _ = candidates.Remove(pick);
            picks.Add((day, pick));
            if (!byDay.TryGetValue(day, out var taken))
            {
                byDay[day] = taken = [with(StringComparer.OrdinalIgnoreCase)];
            }

            taken.UnionWith(MainsOf(pick));
        }

        return picks;
    }

    /// <summary>
    /// Main ingredients that count for variety. Catch-all names of the knowledge base
    /// ("gemüse allgemein", "Pilze (allgemein)") say nothing about the dish and are left out.
    /// </summary>
    private static HashSet<string> MainsOf(RecipeListItem recipe) =>
        [with(StringComparer.OrdinalIgnoreCase), .. (recipe.MainIngredients ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n) && !n.Contains("allgemein", StringComparison.OrdinalIgnoreCase))
            .Select(n => n.Trim())];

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
