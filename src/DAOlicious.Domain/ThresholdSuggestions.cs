namespace DAOlicious.Domain;

/// <summary>
/// An offer to count small amounts as fine (docs/features/personal-thresholds.md): of an avoided trait or, with
/// <see cref="Food"/>, of one ingredient up to <see cref="UpToGrams"/> per serving.
/// </summary>
/// <param name="Trait">The dose-sensitive trait (one of <see cref="TraitDoseRule.Dosable"/>); None for an ingredient offer.</param>
/// <param name="Tolerated">Meals in the window that went well with it (trait: only small amounts; ingredient: a known amount).</param>
/// <param name="Food">Canonical name of the ingredient (ingredient offers only).</param>
/// <param name="UpToGrams">Grams per serving the offer counts as fine (ingredient offers only).</param>
/// <param name="Logged">
/// The range of the tolerated amounts the offer counts, in whole grams (ingredient offers only), so the
/// person sees more than the median before choosing an amount.
/// </param>
public sealed record ThresholdOffer(FoodTraits Trait, int Tolerated, string? Food = null, int? UpToGrams = null, GramRange? Logged = null)
{
    /// <summary>Prefix of the keys of ingredient offers, so they never collide with a trait name.</summary>
    public const string FoodKeyPrefix = "food:";

    /// <summary>Key of the offer, stored with "Not now".</summary>
    public string Key => Food is null ? Trait.ToString() : FoodKeyPrefix + Food;
}

/// <summary>The smallest and largest of a person's logged amounts in whole grams: the smallest rounded down, the largest up.</summary>
public sealed record GramRange(int From, int To)
{
    /// <summary>The range of some logged amounts; null without any.</summary>
    public static GramRange? Of(IReadOnlyList<decimal> grams)
    {
        ArgumentNullException.ThrowIfNull(grams);
        return grams.Count == 0
            ? null
            : new GramRange(Math.Max(1, (int)Math.Floor(grams.Min())), Math.Max(1, (int)Math.Ceiling(grams.Max())));
    }

    /// <summary>Whether every logged amount was (about) the same.</summary>
    public bool IsSingle => From == To;
}

/// <summary>A "Not now" on an offer: which one, on which day and with how many tolerated meals.</summary>
public sealed record ThresholdDismissal(string Key, DateOnly On, int Tolerated);

/// <summary>
/// Suggests thresholds from the person's own counts (docs/features/personal-thresholds.md): pure, deterministic counting
/// like <see cref="DiaryPatterns"/>, no inference. A trait is offered when the person avoids it
/// without "small amounts are fine", ate it only in small amounts in at least
/// <see cref="MinTolerated"/> meals of the last <see cref="WindowDays"/> days without
/// complaints afterwards, and no meal with it in any amount was followed by complaints.
/// Nothing changes without the person's "Yes".
/// </summary>
public static class ThresholdSuggestions
{
    /// <summary>Days counted back from today.</summary>
    public const int WindowDays = 90;

    /// <summary>Tolerated meals an offer needs.</summary>
    public const int MinTolerated = 5;

    /// <summary>A dismissed offer comes back after this many days ...</summary>
    public const int DismissDays = 30;

    /// <summary>... and this many more tolerated meals.</summary>
    public const int DismissMoreMeals = 3;

    /// <summary>At most this many offers show at a time.</summary>
    public const int MaxOffers = 2;

    /// <summary>An ingredient offer is rounded down to this step in grams ...</summary>
    public const int GramStep = 5;

    /// <summary>... and to whole grams below this amount.</summary>
    public const int FineBelow = 10;

    /// <summary>The offers for one person.</summary>
    /// <param name="meals">The person's counted meals (<see cref="DiaryPatterns.FromEntries"/> plus answers); meals of a marked day are left out.</param>
    /// <param name="settings">The person's settings.</param>
    /// <param name="phase">The running elimination phase, if any: no offers during avoidance or tests.</param>
    /// <param name="dismissed">The person's "Not now" answers.</param>
    /// <param name="today">Today in the household's zone.</param>
    /// <param name="notByAmount">
    /// Foods that also carry a trait the person avoids without a published threshold (an
    /// allergen, a diet): never an ingredient offer, an allergy is not a matter of amount.
    /// </param>
    public static IReadOnlyList<ThresholdOffer> For(
        IReadOnlyList<CountedMeal> meals,
        IntoleranceSettings settings,
        DietPhase? phase,
        IReadOnlyList<ThresholdDismissal> dismissed,
        DateOnly today,
        IReadOnlySet<string>? notByAmount = null)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dismissed);
        if (phase is DietPhase.Avoidance or DietPhase.Testing)
        {
            return [];
        }

        var from = today.AddDays(-WindowDays);
        // Meals of a marked day count neither way (docs/plans/diary-cofactors.md).
        var recent = meals.Where(m => m.MarkedDay is null && m.On is { } on && on >= from && on <= today).ToList();
        var open = settings.EffectiveAvoid & TraitDoseRule.Dosable & ~settings.SmallAmountsFine;
        var traits = Enum.GetValues<FoodTraits>()
            .Where(t => t != FoodTraits.None && (open & t) == t && IsSingle(t))
            .Select(t => Offer(t, recent))
            .OfType<ThresholdOffer>()
            .OrderByDescending(o => o.Tolerated)
            .ThenBy(o => o.Trait)
            .ToList();
        // A trait on offer covers its foods: no second offer for the honey behind "fructose".
        var offered = traits.Aggregate(FoodTraits.None, (all, o) => all | o.Trait);
        var foods = recent
            .SelectMany(m => m.Foods)
            .Where(f => CountsAgainst(f, settings, offered) && !(notByAmount ?? new HashSet<string>()).Any(n => TasteRule.MatchesWhole(f.Name, n)))
            .Select(f => f.Name)
            .DistinctBy(TasteRule.Normalize)
            .Select(name => FoodOffer(name, recent))
            .OfType<ThresholdOffer>()
            .OrderByDescending(o => o.Tolerated)
            .ThenBy(o => o.Food, StringComparer.Ordinal);
        return [.. traits.Concat(foods).Where(o => !IsDismissed(o, dismissed, today)).Take(MaxOffers)];
    }

    /// <summary>
    /// The amount an ingredient offer counts as fine: the median of the tolerated amounts,
    /// rounded down to <see cref="GramStep"/> g (whole grams below <see cref="FineBelow"/> g), so
    /// it stays below half of the good experiences. Null when that leaves nothing.
    /// </summary>
    public static int? UpTo(IReadOnlyList<decimal> grams)
    {
        ArgumentNullException.ThrowIfNull(grams);
        if (grams.Count == 0)
        {
            return null;
        }

        var sorted = grams.Order().ToList();
        var mid = sorted.Count / 2;
        var median = sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
        var step = median < FineBelow ? 1 : GramStep;
        var upTo = (int)Math.Floor(median / step) * step;
        return upTo >= 1 ? upTo : null;
    }

    /// <summary>
    /// Whether a food counts against the person by the list in a way an amount can lift: a
    /// histamine or lactose load on an active axis, or an avoided dose-sensitive trait. Foods
    /// already on the person's own lists are left alone, and so is a trait that has its own offer.
    /// </summary>
    private static bool CountsAgainst(DiaryFood food, IntoleranceSettings settings, FoodTraits offered)
    {
        if (settings.DoesNotTolerate(food.Name) || (settings.Tolerated ?? []).Any(w => TasteRule.MatchesWhole(w, food.Name)))
        {
            return false;
        }

        const FoodLoads histamine = FoodLoads.Histamine | FoodLoads.Amines | FoodLoads.Liberator | FoodLoads.DaoBlocker | FoodLoads.Freshness;
        var dosed = (food.Doses ?? new Dictionary<FoodTraits, DoseClass>()).Keys
            .Aggregate(FoodTraits.None, (all, t) => all | t);
        return (settings.HistamineActive && (food.Loads & histamine) != FoodLoads.None)
            || (settings.LactoseActive && food.Loads.HasFlag(FoodLoads.Lactose))
            || (dosed & settings.EffectiveAvoid & ~settings.SmallAmountsFine & ~offered) != FoodTraits.None;
    }

    /// <summary>
    /// The offer for one food, all its spellings together. A "Yes" lifts every name the word
    /// matches (<see cref="TasteRule.MatchesWhole"/>), so complaints after any of them rule it out.
    /// </summary>
    private static ThresholdOffer? FoodOffer(string name, List<CountedMeal> meals)
    {
        var grams = new List<decimal>();
        foreach (var meal in meals)
        {
            if (meal.FollowedByComplaints && meal.Foods.Any(f => TasteRule.MatchesWhole(name, f.Name)))
            {
                return null;
            }

            var eaten = meal.Foods.Where(f => TasteRule.SameWord(f.Name, name)).ToList();
            if (eaten.Count == 0)
            {
                continue;
            }

            if (eaten.Sum(f => f.Grams) is { } sum && eaten.TrueForAll(f => f.Grams is > 0m))
            {
                grams.Add(sum);
            }
        }

        return grams.Count >= MinTolerated && UpTo(grams) is { } upTo
            ? new ThresholdOffer(FoodTraits.None, grams.Count, name, upTo, GramRange.Of(grams))
            : null;
    }

    /// <summary>The "Not now" answers among a person's diary entries.</summary>
    public static IReadOnlyList<ThresholdDismissal> Dismissals(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return
        [
            .. entries
                .Where(e => e is { Kind: DiaryKind.ThresholdDismissed, Title: not null })
                .Select(e => new ThresholdDismissal(e.Title!, DateOnly.FromDateTime(e.At.DateTime), e.Count)),
        ];
    }

    private static ThresholdOffer? Offer(FoodTraits trait, List<CountedMeal> meals)
    {
        var tolerated = 0;
        foreach (var meal in meals)
        {
            var doses = meal.Foods
                .Select(f => f.Doses is { } d && d.TryGetValue(trait, out var dose) ? dose : (DoseClass?)null)
                .OfType<DoseClass>()
                .ToList();
            if (doses.Count == 0)
            {
                continue;
            }

            if (meal.FollowedByComplaints)
            {
                return null;
            }

            if (doses.TrueForAll(d => d == DoseClass.Small))
            {
                tolerated++;
            }
        }

        return tolerated >= MinTolerated ? new ThresholdOffer(trait, tolerated) : null;
    }

    private static bool IsDismissed(ThresholdOffer offer, IReadOnlyList<ThresholdDismissal> dismissed, DateOnly today)
    {
        var last = dismissed.Where(d => TasteRule.SameWord(d.Key, offer.Key)).MaxBy(d => d.On);
        return last is not null
            && (today < last.On.AddDays(DismissDays) || offer.Tolerated < last.Tolerated + DismissMoreMeals);
    }

    private static bool IsSingle(FoodTraits trait) => (trait & (trait - 1)) == 0;
}
