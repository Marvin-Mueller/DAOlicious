namespace DAOlicious.Domain;

/// <summary>A nutrient the diary watches during an elimination phase (wish 44, docs/features/nutrient-gaps.md point 1).</summary>
public enum GapNutrient
{
    /// <summary>Dietary fibre in grams (left out with wheat, rye and legumes).</summary>
    Fibre = 0,

    /// <summary>Calcium in milligrams (left out with milk products).</summary>
    Calcium = 1,
}

/// <summary>
/// Last week's meals carried clearly less of a nutrient than the person's own meals before the
/// phase. Averages are per counted meal (a meal with values), in the nutrient's unit.
/// </summary>
/// <param name="Nutrient">Which nutrient.</param>
/// <param name="Before">Average per counted meal in the days before the phase started.</param>
/// <param name="LastWeek">Average per counted meal in the last completed week inside the phase.</param>
/// <param name="MealsBefore">Counted meals before the phase.</param>
/// <param name="MealsLastWeek">Counted meals last week.</param>
public sealed record NutrientGap(GapNutrient Nutrient, decimal Before, decimal LastWeek, int MealsBefore, int MealsLastWeek);

/// <summary>
/// Nutrient gaps during an elimination phase (wish 44b, docs/features/nutrient-gaps.md point 3): compares
/// the person with their own meals before the phase, never with a daily target, because most
/// people log only some meals. Pure: it only reads the entries and their stored snapshots.
/// </summary>
public static class NutrientGaps
{
    /// <summary>Days before the phase start whose meals make the comparison value.</summary>
    public const int BeforeDays = 28;

    /// <summary>Fewest counted meals before the phase for a comparison.</summary>
    public const int MinMealsBefore = 6;

    /// <summary>Fewest counted meals last week for a comparison.</summary>
    public const int MinMealsLastWeek = 4;

    /// <summary>Last week below this share of before is a gap.</summary>
    public const decimal GapBelow = 0.75m;

    /// <summary>The nutrients watched, in display order.</summary>
    public static readonly IReadOnlyList<GapNutrient> Watched = [GapNutrient.Fibre, GapNutrient.Calcium];

    /// <summary>
    /// Least amount per serving for a recipe to be named as bringing more of a nutrient: 15 % of
    /// the daily reference. Fibre: 3.75 g of the EFSA adequate intake of 25 g a day for adults
    /// (EFSA Journal 2010;8(3):1462). Calcium: 120 mg of the nutrient reference value of 800 mg
    /// (EU 1169/2011, annex XIII part A).
    /// </summary>
    public static decimal MinPerServing(GapNutrient nutrient) => nutrient switch
    {
        GapNutrient.Fibre => 3.75m,
        GapNutrient.Calcium => 120m,
        _ => throw new ArgumentOutOfRangeException(nameof(nutrient), nutrient, null),
    };

    /// <summary>The amount of <paramref name="nutrient"/> in a value set; null when it is not known.</summary>
    public static decimal? Amount(Nutrients values, GapNutrient nutrient)
    {
        ArgumentNullException.ThrowIfNull(values);
        return nutrient switch
        {
            GapNutrient.Fibre => values.Fibre,
            GapNutrient.Calcium => values.Calcium,
            _ => null,
        };
    }

    /// <summary>
    /// When the running elimination diet began: the first phase entry of the unbroken run of
    /// phase entries of the current diet (the avoidance start, so testing and long term compare
    /// with the time before the whole diet); null without a running phase.
    /// </summary>
    public static DateTimeOffset? DietStart(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var phases = entries.Where(e => e.Kind == DiaryKind.Phase).OrderByDescending(e => e.At).ToList();
        if (phases.Count == 0 || phases[0].Phase == DietPhase.None)
        {
            return null;
        }

        var diet = phases[0].Diet;
        return phases.TakeWhile(e => e.Phase != DietPhase.None && e.Diet == diet).Min(e => e.At);
    }

    /// <summary>
    /// The gaps of the running phase, fibre first; empty without a phase, without a completed
    /// week inside it, with too few counted meals on either side, or when last week is at least
    /// <see cref="GapBelow"/> of before. Last week is the last completed Monday to Sunday, so the
    /// answer stays the same all week.
    /// </summary>
    /// <param name="entries">The person's diary entries.</param>
    /// <param name="today">Today in the household's zone.</param>
    /// <param name="localDate">Local calendar day of a moment (the household's zone).</param>
    public static IReadOnlyList<NutrientGap> For(IEnumerable<DiaryEntry> entries, DateOnly today, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var all = entries.ToList();
        if (DietStart(all) is not { } start)
        {
            return [];
        }

        var startDay = localDate(start);
        var lastMonday = DiaryNutrition.MondayOf(today).AddDays(-7);
        if (startDay > lastMonday)
        {
            return [];
        }

        var meals = all.Where(e => e is { Kind: DiaryKind.Meal, Nutrition: not null }).Select(e => (Day: localDate(e.At), e.Nutrition!.Values)).ToList();
        var before = meals.Where(m => m.Day >= startDay.AddDays(-BeforeDays) && m.Day < startDay).Select(m => m.Values).ToList();
        var lastWeek = meals.Where(m => m.Day >= lastMonday && m.Day <= lastMonday.AddDays(6)).Select(m => m.Values).ToList();
        List<NutrientGap> gaps = [];
        foreach (var nutrient in Watched)
        {
            var was = Known(before, nutrient);
            var now = Known(lastWeek, nutrient);
            if (was.Count < MinMealsBefore || now.Count < MinMealsLastWeek)
            {
                continue;
            }

            var wasAverage = was.Average();
            var nowAverage = now.Average();
            if (wasAverage > 0m && nowAverage < wasAverage * GapBelow)
            {
                gaps.Add(new NutrientGap(nutrient, wasAverage, nowAverage, was.Count, now.Count));
            }
        }

        return gaps;
    }

    private static List<decimal> Known(IEnumerable<Nutrients> meals, GapNutrient nutrient) =>
        [.. meals.Select(m => Amount(m, nutrient)).OfType<decimal>()];
}

/// <summary>A household recipe named under a gap, with its amount per serving for the person.</summary>
/// <param name="Id">Recipe id.</param>
/// <param name="Title">Shown title.</param>
/// <param name="Verdict">Verdict for the person alone.</param>
/// <param name="Amount">Amount of the nutrient in one serving, with the person's substitutes.</param>
/// <param name="Unchecked">Yellow only because of lines no list knows ("Ungeprüft", ADR 0074).</param>
public sealed record GapRecipe(string Id, string Title, Verdict Verdict, decimal Amount, bool Unchecked = false);

/// <summary>
/// Which recipes a gap names (docs/features/nutrient-gaps.md point 5): Green before Yellow, a
/// known swap ("Mit Anpassung") before an unchecked line ("Ungeprüft", ADR 0074), never Red,
/// at least <see cref="NutrientGaps.MinPerServing"/>, most first, ties by title, at most three. Pure.
/// </summary>
public static class GapRecipes
{
    /// <summary>Most recipes named under one gap.</summary>
    public const int Max = 3;

    /// <summary>
    /// Picks from <paramref name="candidates"/> (id, title, verdict for the person, whether that
    /// Yellow is only unchecked lines, one serving for the person or null when its values are not shown).
    /// </summary>
    public static IReadOnlyList<GapRecipe> Pick(IEnumerable<(string Id, string Title, Verdict Verdict, bool Unchecked, MealNutrition? Serving)> candidates, GapNutrient nutrient)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var least = NutrientGaps.MinPerServing(nutrient);
        return [.. candidates
            .Where(c => c.Verdict != Verdict.Red && c.Serving is not null)
            .Select(c => (c.Id, c.Title, c.Verdict, Unchecked: c.Verdict == Verdict.Yellow && c.Unchecked, Amount: NutrientGaps.Amount(c.Serving!.Values, nutrient)))
            .Where(c => c.Amount >= least)
            .OrderBy(c => Order(c.Verdict, c.Unchecked))
            .ThenByDescending(c => c.Amount)
            .ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .DistinctBy(c => c.Id, StringComparer.Ordinal)
            .Take(Max)
            .Select(c => new GapRecipe(c.Id, c.Title, c.Verdict, c.Amount!.Value, c.Unchecked))];
    }

    /// <summary>Green, then a known swap, then "Ungeprüft".</summary>
    private static int Order(Verdict verdict, bool @unchecked) => (verdict == Verdict.Green, @unchecked) switch
    {
        (true, _) => 0,
        (false, false) => 1,
        (false, true) => 2,
    };
}
