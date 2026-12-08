namespace DAOlicious.Domain;

/// <summary>
/// An offer to count small amounts of an avoided trait as fine (ADR 0035, wish 16b).
/// </summary>
/// <param name="Trait">The dose-sensitive trait (one of <see cref="TraitDoseRule.Dosable"/>).</param>
/// <param name="Tolerated">Meals in the window with the trait only in small amounts and no complaints afterwards.</param>
public sealed record ThresholdOffer(FoodTraits Trait, int Tolerated)
{
    /// <summary>Key of the offer, stored with "Not now".</summary>
    public string Key => Trait.ToString();
}

/// <summary>A "Not now" on an offer: which one, on which day and with how many tolerated meals.</summary>
public sealed record ThresholdDismissal(string Key, DateOnly On, int Tolerated);

/// <summary>
/// Suggests thresholds from the person's own counts (ADR 0035): pure, deterministic counting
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

    /// <summary>The offers for one person.</summary>
    /// <param name="meals">The person's counted meals (<see cref="DiaryPatterns.FromEntries"/> plus answers).</param>
    /// <param name="settings">The person's settings.</param>
    /// <param name="phase">The running elimination phase, if any: no offers during avoidance or tests.</param>
    /// <param name="dismissed">The person's "Not now" answers.</param>
    /// <param name="today">Today in the household's zone.</param>
    public static IReadOnlyList<ThresholdOffer> For(
        IReadOnlyList<CountedMeal> meals,
        IntoleranceSettings settings,
        DietPhase? phase,
        IReadOnlyList<ThresholdDismissal> dismissed,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dismissed);
        if (phase is DietPhase.Avoidance or DietPhase.Testing)
        {
            return [];
        }

        var from = today.AddDays(-WindowDays);
        var recent = meals.Where(m => m.On is { } on && on >= from && on <= today).ToList();
        var open = settings.EffectiveAvoid & TraitDoseRule.Dosable & ~settings.SmallAmountsFine;
        return
        [
            .. Enum.GetValues<FoodTraits>()
                .Where(t => t != FoodTraits.None && (open & t) == t && IsSingle(t))
                .Select(t => Offer(t, recent))
                .OfType<ThresholdOffer>()
                .Where(o => !IsDismissed(o, dismissed, today))
                .OrderByDescending(o => o.Tolerated)
                .ThenBy(o => o.Trait)
                .Take(MaxOffers),
        ];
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
        var last = dismissed.Where(d => d.Key == offer.Key).MaxBy(d => d.On);
        return last is not null
            && (today < last.On.AddDays(DismissDays) || offer.Tolerated < last.Tolerated + DismissMoreMeals);
    }

    private static bool IsSingle(FoodTraits trait) => (trait & (trait - 1)) == 0;
}
