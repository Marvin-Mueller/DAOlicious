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
    /// or after: first within the best remaining category; only when all of those overlap, an
    /// untagged recipe with known main ingredients may step in (never a soup or salad for a
    /// main dish). When nothing varied is left, the best remaining recipe is taken anyway.
    /// Within the best category, a varied recipe whose main ingredients are in season in the
    /// evening's month comes first (stored masks, ADR 0039).
    /// </summary>
    /// <param name="evaluated">The recipe list, evaluated for the party (deleted ones already left out).</param>
    /// <param name="planned">List items of planned recipes that are not in <paramref name="evaluated"/>
    /// (red for this party, planned for another one), so their main ingredients still count.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="weekStart">Monday of the week to fill.</param>
    /// <param name="today">Household's today.</param>
    /// <param name="mode">Which recipes may be picked; null is the plain fill (<see cref="WeekFillMode.Plain"/>).</param>
    public static IReadOnlyList<(DateOnly Day, RecipeListItem Recipe)> Suggest(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly weekStart,
        DateOnly today,
        IReadOnlyList<RecipeListItem>? planned = null,
        WeekFillMode? mode = null) =>
        Fill(evaluated, extras, plan, weekStart, today, planned, mode).Picks;

    /// <summary>
    /// <see cref="Suggest"/>, within a weekly <paramref name="budget"/> when there is one
    /// (docs/features/budget.md point 8): within the same category rank, and after Green before
    /// Yellow, the cheaper candidate comes first (unknown cost counts as the median of the known
    /// ones); season and variety still choose among them as without a budget. The fill stops,
    /// leaving the remaining evenings open, as soon as the next pick would take the week's cost
    /// over the budget. A recipe's cost counts all its items, also those another meal of the
    /// week buys too, so the fill rather stops early than goes over. Cost never changes a
    /// verdict and never ranks a recipe above a better category or a Yellow one above a Green one.
    /// With a <paramref name="taste"/>, each evening first asks for what it wishes among the dishes of the
    /// best category and the same verdict (<see cref="WeekFillTaste"/>): the people's turns go round, every
    /// third evening is something new, and what somebody dislikes comes after everything else. When the budget
    /// has no room for the other dishes, a disliked one that fits is planned before the fill stops.
    /// </summary>
    public static WeekFillResult Fill(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly weekStart,
        DateOnly today,
        IReadOnlyList<RecipeListItem>? planned = null,
        WeekFillMode? mode = null,
        WeekFillBudget? budget = null,
        WeekFillTaste? taste = null)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(plan);

        var candidates = Candidates(evaluated, extras, plan, weekStart, mode ?? WeekFillMode.Plain);
        var costs = budget?.Costs(candidates.Select(c => c.Recipe));
        if (costs is not null)
        {
            // Stable sort: the week's shuffle stays the tie-break between equal costs.
            candidates = [.. candidates
                .OrderBy(c => c.Rank)
                .ThenBy(c => c.Recipe.PickOrder)
                .ThenBy(c => costs[c.Recipe.Id])];
        }

        var spent = budget?.Planned ?? 0;

        // Main ingredients per day around the week, from what is planned already (any verdict).
        var byDay = MainsByDay(evaluated, planned, plan, weekStart.AddDays(-1), weekStart.AddDays(7));

        var picks = new List<(DateOnly Day, RecipeListItem Recipe)>();
        foreach (var day in OpenEvenings(plan, weekStart, today))
        {
            if (candidates.Count == 0)
            {
                break;
            }

            HashSet<string> neighbours = [with(StringComparer.OrdinalIgnoreCase), .. byDay.GetValueOrDefault(day.AddDays(-1)) ?? [], .. byDay.GetValueOrDefault(day.AddDays(1)) ?? []];
            var pick = Choose(Wished(candidates, day, taste), day, neighbours, taste);
            if (budget is not null && costs is not null)
            {
                var left = budget.Budget - spent;
                if (costs[pick.Recipe.Id] > left)
                {
                    // Disliked dishes were only kept for last: they come before an evening stays open.
                    var affordable = KeptForLast(candidates, pick, day, taste).Where(c => costs[c.Recipe.Id] <= left).ToList();
                    if (affordable.Count == 0)
                    {
                        return new WeekFillResult(picks, StoppedAtBudget: true);
                    }

                    pick = Choose(affordable, day, neighbours, taste);
                }

                spent += costs[pick.Recipe.Id];
            }

            _ = candidates.RemoveAll(c => c.Recipe.Id == pick.Recipe.Id);
            picks.Add((day, pick.Recipe));
            if (!byDay.TryGetValue(day, out var taken))
            {
                byDay[day] = taken = [with(StringComparer.OrdinalIgnoreCase)];
            }

            taken.UnionWith(pick.Mains);
        }

        return new WeekFillResult(picks, StoppedAtBudget: false);
    }

    /// <summary>
    /// The evening's dish from <paramref name="pool"/> (not empty, best category first). In season on that
    /// day comes first within the best category, never above a better category, never above what the evening
    /// wishes and never at the cost of variety.
    /// </summary>
    private static (RecipeListItem Recipe, int Rank, HashSet<string> Mains) Choose(
        List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> pool, DateOnly day, HashSet<string> neighbours, WeekFillTaste? taste)
    {
        var best = pool[0].Rank;
        var varied = pool.FindIndex(c => c.Rank == best && !c.Mains.Overlaps(neighbours));
        var wish = varied < 0 ? null : taste?.Wish(pool[varied].Recipe, day);
        var index = varied < 0
            ? pool.FindIndex(c => c.Rank <= UntaggedRank && c.Mains.Count > 0 && !c.Mains.Overlaps(neighbours))
            : pool.FindIndex(c => c.Rank == best && taste?.Wish(c.Recipe, day) == wish && InSeason(c.Recipe, day) && !c.Mains.Overlaps(neighbours));
        return pool[Math.Max(index, Math.Max(varied, 0))];
    }

    /// <summary>
    /// The disliked dishes <see cref="Wished"/> left out although their category and verdict are as good as
    /// those of <paramref name="pick"/>; none when the pick is a disliked dish itself.
    /// </summary>
    private static IEnumerable<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> KeptForLast(
        List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> candidates,
        (RecipeListItem Recipe, int Rank, HashSet<string> Mains) pick, DateOnly day, WeekFillTaste? taste) =>
        taste is null || taste.Wish(pick.Recipe, day) == TasteStep.Disliked
            ? []
            : candidates.Where(c =>
                (c.Rank, c.Recipe.PickOrder).CompareTo((pick.Rank, pick.Recipe.PickOrder)) <= 0
                && taste.Wish(c.Recipe, day) == TasteStep.Disliked);

    /// <summary>
    /// The candidates in the order the evening wishes them, within category and verdict. The sort is
    /// stable, so cost and the week's shuffle still decide among equally wished dishes. What somebody
    /// dislikes is left out while the best category has something else, even if that repeats an ingredient.
    /// </summary>
    private static List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> Wished(
        List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> candidates, DateOnly day, WeekFillTaste? taste)
    {
        if (taste is null)
        {
            return candidates;
        }

        var wished = candidates.OrderBy(c => c.Rank).ThenBy(c => c.Recipe.PickOrder).ThenBy(c => taste.Wish(c.Recipe, day)).ToList();
        return taste.Wish(wished[0].Recipe, day) == TasteStep.Disliked
            ? wished
            : [.. wished.Where(c => taste.Wish(c.Recipe, day) != TasteStep.Disliked)];
    }

    /// <summary>
    /// The dinners the mode may pick for the week, in order: category rank, then Green before
    /// Yellow and "Mit Anpassung" before "Ungeprüft" (only "Surprise me" keeps Yellow), then a hash of mode, week and id that is stable
    /// for a week. Nothing planned this week or the week before. The plain fill's seed is the
    /// week alone, so its order is the one of <see cref="Ranked(IEnumerable{RecipeListItem}, int, IReadOnlyDictionary{string, RecipeExtras}, IReadOnlySet{string}, string)"/> with Green (0).
    /// </summary>
    internal static List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> Candidates(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly weekStart,
        WeekFillMode mode) =>
        Ranked(evaluated, mode.Keeps, extras, Recent(plan, weekStart.AddDays(-7), weekStart.AddDays(6)), mode.Seed + MealPlanEndpoints.Iso(weekStart));

    /// <summary>Ids of recipes planned from <paramref name="from"/> to <paramref name="to"/> (both included).</summary>
    internal static HashSet<string> Recent(IReadOnlyList<PlannedMeal> plan, DateOnly from, DateOnly to) =>
        plan.Where(m => m.Day >= from && m.Day <= to).Select(m => m.RecipeId).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Dinner candidates of one <see cref="RecipeListItem.PickOrder"/> (Green, "Mit Anpassung",
    /// "Ungeprüft") that are not in <paramref name="recent"/>: main dishes first, then untagged
    /// ones, soups and salads (never sides or desserts), shuffled stably by
    /// <paramref name="seed"/> within a category.
    /// </summary>
    internal static List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> Ranked(
        IEnumerable<RecipeListItem> evaluated, int pickOrder, IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlySet<string> recent, string seed) =>
        Ranked(evaluated, r => r.PickOrder == pickOrder, extras, recent, seed);

    /// <summary>
    /// Dinner candidates that <paramref name="keep"/> allows and that are not in
    /// <paramref name="recent"/>: by category as above, then <see cref="RecipeListItem.PickOrder"/>
    /// (Green, "Mit Anpassung", "Ungeprüft"), then shuffled
    /// stably by <paramref name="seed"/>.
    /// </summary>
    internal static List<(RecipeListItem Recipe, int Rank, HashSet<string> Mains)> Ranked(
        IEnumerable<RecipeListItem> evaluated, Func<RecipeListItem, bool> keep, IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlySet<string> recent, string seed) =>
        [.. evaluated
            .Where(r => keep(r) && !recent.Contains(r.Id))
            .Select(r => (Recipe: r, Rank: Rank(RecipeTags.Effective(r.Tags, extras.GetValueOrDefault(r.Id)))))
            .Where(c => c.Rank is not null)
            .OrderBy(c => c.Rank)
            .ThenBy(c => c.Recipe.PickOrder)
            .ThenBy(c => Shuffle(seed, c.Recipe.Id))
            .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
            .Select(c => (c.Recipe, Rank: c.Rank!.Value, Mains: MainsOf(c.Recipe)))];

    /// <summary>Main ingredients of the planned meals per day from <paramref name="from"/> to <paramref name="to"/> (any verdict).</summary>
    internal static Dictionary<DateOnly, HashSet<string>> MainsByDay(
        IReadOnlyList<RecipeListItem> evaluated, IReadOnlyList<RecipeListItem>? planned, IReadOnlyList<PlannedMeal> plan, DateOnly from, DateOnly to)
    {
        var mains = evaluated.Concat(planned ?? [])
            .GroupBy(r => r.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => MainsOf(g.First()), StringComparer.Ordinal);
        return plan
            .Where(m => m.Day >= from && m.Day <= to)
            .GroupBy(m => m.Day)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(m => mains.GetValueOrDefault(m.RecipeId) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The recipe's stored season mask covers the planned day's month (ADR 0039); neutral recipes never do.</summary>
    private static bool InSeason(RecipeListItem recipe, DateOnly day) => recipe.Season?.InSeason(day.Month) == true;

    /// <summary>Main ingredients that count for variety, as stored by the ingest.</summary>
    internal static HashSet<string> MainsOf(RecipeListItem recipe) =>
        [with(StringComparer.OrdinalIgnoreCase), .. (recipe.MainIngredients ?? [])
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())];

    /// <summary>Rank of recipes without a category (see <see cref="Rank"/>).</summary>
    private const int UntaggedRank = 1;

    /// <summary>0 = main dish, 1 = no category, 2 = light dinner, null = not a dinner.</summary>
    private static int? Rank(IReadOnlyList<string> tags) => tags switch
    {
        [] => 1,
        _ when Dinners.Any(t => RecipeTags.Has(tags, t)) => 0,
        _ when LightDinners.Any(t => RecipeTags.Has(tags, t)) => 2,
        _ => null,
    };

    /// <summary>FNV-1a over week and id: stable across processes (string.GetHashCode is randomised per process).</summary>
    internal static uint Shuffle(string seed, string id)
    {
        var hash = 2166136261u;
        foreach (var c in $"{seed}|{id}")
        {
            hash = (hash ^ c) * 16777619u;
        }

        return hash;
    }
}
