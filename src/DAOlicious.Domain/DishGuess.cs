namespace DAOlicious.Domain;

/// <summary>How big the serving was, compared with the one the photo was estimated for.</summary>
public enum PortionSize
{
    /// <summary>As estimated.</summary>
    Normal = 0,

    /// <summary>Clearly less.</summary>
    Small = 1,

    /// <summary>Clearly more.</summary>
    Large = 2,
}

/// <summary>One food of a dish guessed from a photo (docs/features/plate-photo.md).</summary>
/// <param name="Name">Name as shown.</param>
/// <param name="CanonicalName">Canonical (German) name; the person's answers go by it.</param>
/// <param name="Likely">Typical for the dish, but not to be seen on the photo.</param>
/// <param name="GramsLow">Fewest plausible grams per serving; null when nobody estimated any.</param>
/// <param name="GramsHigh">Most plausible grams per serving.</param>
/// <param name="Per100g">Values per 100 g; null when the food table lacks the food.</param>
/// <param name="Unrated">No list knows the food, so nobody can say what it carries.</param>
public sealed record GuessedFood(
    string Name, string CanonicalName, bool Likely, decimal? GramsLow = null, decimal? GramsHigh = null, Nutrients? Per100g = null, bool Unrated = false);

/// <summary>
/// What the person said about a guessed dish: <paramref name="In"/> and <paramref name="Out"/> hold
/// canonical names. A visible food counts until it is taken out, a likely one only once it is confirmed.
/// </summary>
public sealed record GuessAnswers(IReadOnlySet<string> In, IReadOnlySet<string> Out, PortionSize Portion = PortionSize.Normal)
{
    /// <summary>Nothing corrected yet.</summary>
    public static readonly GuessAnswers None = new(new HashSet<string>(), new HashSet<string>());
}

/// <summary>Values of a guessed serving, and the confirmed and open foods they leave out.</summary>
public sealed record GuessedNutrition(MealNutrition Values, IReadOnlyList<string> Uncounted);

/// <summary>
/// Turns a dish guessed from a photo and the person's corrections into what the diary may keep:
/// the confirmed foods, and values as a span. Pure: it only adds what the ingest stored.
/// </summary>
public static class DishGuess
{
    /// <summary>Share of the confirmed grams the food table must know before values are shown (as for recipes, ADR 0031).</summary>
    public const decimal MinCoverage = 0.8m;

    /// <summary>Whether the food was on the plate as far as the person confirmed.</summary>
    public static bool IsConfirmed(GuessedFood food, GuessAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(food);
        ArgumentNullException.ThrowIfNull(answers);
        return !answers.Out.Contains(food.CanonicalName) && (!food.Likely || answers.In.Contains(food.CanonicalName));
    }

    /// <summary>Whether nobody knows yet: a likely food without an answer.</summary>
    public static bool IsOpen(GuessedFood food, GuessAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(food);
        ArgumentNullException.ThrowIfNull(answers);
        return food.Likely && !answers.Out.Contains(food.CanonicalName) && !answers.In.Contains(food.CanonicalName);
    }

    /// <summary>
    /// The span of the serving: at least the confirmed foods at their fewest grams, at most those at
    /// their most grams plus every open food. Foods without grams or values are named instead
    /// (<see cref="GuessedNutrition.Uncounted"/>). Null when too little of the plate is in the food table.
    /// </summary>
    public static GuessedNutrition? Nutrition(IEnumerable<GuessedFood> foods, GuessAnswers answers)
    {
        ArgumentNullException.ThrowIfNull(foods);
        ArgumentNullException.ThrowIfNull(answers);
        var all = foods.ToList();
        var confirmed = all.Where(f => IsConfirmed(f, answers)).ToList();
        var weighed = confirmed.Sum(f => f.GramsHigh ?? 0m);
        if (weighed <= 0m || confirmed.Where(Counts).Sum(f => f.GramsHigh!.Value) < weighed * MinCoverage)
        {
            return null;
        }

        var factor = Factor(answers.Portion);
        var low = Sum(confirmed, f => f.GramsLow!.Value * factor);
        List<GuessedFood> possible = [.. confirmed, .. all.Where(f => IsOpen(f, answers))];
        var high = Sum(possible, f => f.GramsHigh!.Value * factor);
        return new GuessedNutrition(
            new MealNutrition((low + high).Scale(0.5m), Rough: true, new NutrientSpan(low, high)),
            [.. possible.Where(f => !Counts(f)).Select(f => f.Name)]);
    }

    /// <summary>
    /// Energy ends as shown: rounded away from each other to 50 kcal, so the span never looks more
    /// exact than it is.
    /// </summary>
    public static (int Low, int High) ShownEnergy(NutrientSpan span)
    {
        ArgumentNullException.ThrowIfNull(span);
        return ((int)Math.Floor(span.Low.EnergyKcal / EnergyStep) * EnergyStep, (int)Math.Ceiling(span.High.EnergyKcal / EnergyStep) * EnergyStep);
    }

    private const int EnergyStep = 50;

    private static bool Counts(GuessedFood food) => food is { GramsLow: not null, GramsHigh: not null, Per100g: not null };

    private static Nutrients Sum(IEnumerable<GuessedFood> foods, Func<GuessedFood, decimal> grams) =>
        foods.Where(Counts).Aggregate(Nutrients.Zero, (sum, f) => sum + f.Per100g!.ForGrams(grams(f)));

    private static decimal Factor(PortionSize portion) => portion switch
    {
        PortionSize.Small => 0.7m,
        PortionSize.Large => 1.4m,
        PortionSize.Normal => 1m,
        _ => throw new ArgumentOutOfRangeException(nameof(portion), portion, null),
    };
}
