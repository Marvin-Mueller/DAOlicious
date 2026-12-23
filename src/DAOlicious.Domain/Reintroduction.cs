namespace DAOlicious.Domain;

/// <summary>
/// A suggested test food of one FODMAP group with its day-1 amount (Cambridge University
/// Hospitals NHS leaflet "Reintroducing fermentable carbohydrates"; grams converted where the
/// leaflet gives pieces, approximate).
/// </summary>
/// <param name="Group">The FODMAP group it tests.</param>
/// <param name="Name">Canonical name, as recipe lines and the profile lists use it.</param>
/// <param name="FirstDayGrams">Amount of the first test day in grams; day 2 doubles it, day 3 triples it.</param>
/// <param name="Traits">
/// Allergen and diet traits of the food (not its FODMAP traits): a person who avoids one of them
/// is never offered the food, because an allergy is not tested at home.
/// </param>
public sealed record ReintroductionFood(FodmapGroup Group, string Name, int FirstDayGrams, FoodTraits Traits = FoodTraits.None);

/// <summary>State of one test day in the day strip.</summary>
public enum TestDayState
{
    /// <summary>Still ahead.</summary>
    Planned = 0,

    /// <summary>The amount is due today.</summary>
    Due = 1,

    /// <summary>Eaten, the day check is still open.</summary>
    Open = 2,

    /// <summary>Eaten, a day without complaints.</summary>
    NoComplaints = 3,

    /// <summary>Eaten, mild complaints afterwards: the next amount may follow.</summary>
    Mild = 4,

    /// <summary>Eaten, medium or strong complaints afterwards: the test stops here.</summary>
    Stopped = 5,

    /// <summary>Not eaten because the test stopped earlier.</summary>
    Skipped = 6,
}

/// <summary>What a running test asks of the person now.</summary>
public enum TestStep
{
    /// <summary>The test starts on a later day.</summary>
    Waiting = 0,

    /// <summary>Eat today's amount.</summary>
    Eat = 1,

    /// <summary>Today's amount is eaten and went fine: the next one follows tomorrow.</summary>
    Tomorrow = 2,

    /// <summary>Say how the last test day went before the next amount.</summary>
    Check = 3,

    /// <summary>The test days are over: pause before the next test.</summary>
    Pause = 4,
}

/// <summary>One cell of the day strip.</summary>
/// <param name="Number">Test day 1 to 3.</param>
/// <param name="Grams">Amount of that day.</param>
/// <param name="State">What happened.</param>
public sealed record TestDay(int Number, int Grams, TestDayState State);

/// <summary>A running guided test, as <see cref="Reintroduction.Current"/> reads it from the diary.</summary>
/// <param name="Test">The test entry.</param>
/// <param name="Days">The three test days.</param>
/// <param name="Step">What to do now.</param>
/// <param name="Day">The test day the step is about (1 to 3; the last eaten day in the pause).</param>
/// <param name="EatenAt">When the last test meal was eaten (null before the first).</param>
/// <param name="PauseUntil">Last day of the pause (pause only).</param>
public sealed record RunningTest(DiaryEntry Test, IReadOnlyList<TestDay> Days, TestStep Step, int Day, DateTimeOffset? EatenAt, DateOnly? PauseUntil)
{
    /// <summary>Amount of <see cref="Day"/>.</summary>
    public int Grams => Days[Day - 1].Grams;

    /// <summary>Whether the test stopped early because of medium or strong complaints.</summary>
    public bool StoppedEarly => Days.Any(d => d.State == TestDayState.Stopped);
}

/// <summary>
/// Guided reintroduction (docs/features/reintroduction.md, stage 1): one food of one FODMAP group
/// over three days in rising amounts, a day check after each, then a pause. Published protocols
/// (Monash University, CUH NHS): mild complaints let the next amount follow, medium or strong
/// ones stop the test; a day without a check is never read as "fine". Pure: reads entries,
/// today is passed in; guidance only, no diagnosis.
/// </summary>
public static class Reintroduction
{
    /// <summary>Test days per test.</summary>
    public const int TestDays = FodmapPhases.DaysPerGroup;

    /// <summary>Days of pause after the test days (Monash 2 to 3, CUH "usually three").</summary>
    public const int PauseDays = 3;

    /// <summary>A test without a test meal for this many days ends by itself.</summary>
    public const int AbandonDays = 7;

    /// <summary>Strength from which complaints stop the test (medium).</summary>
    public const int StopStrength = 2;

    /// <summary>Two suggested foods per group where the leaflet names two; the first is the default.</summary>
    public static readonly IReadOnlyList<ReintroductionFood> Foods =
    [
        new(FodmapGroup.Fructose, "Mango", 75),
        new(FodmapGroup.Fructose, "Honig", 7, FoodTraits.Honey),
        new(FodmapGroup.Lactose, "Milch", 125, FoodTraits.Milk),
        new(FodmapGroup.Lactose, "Joghurt", 125, FoodTraits.Milk),
        new(FodmapGroup.Sorbitol, "Avocado", 40),
        new(FodmapGroup.Mannitol, "S\u00fcsskartoffel", 100),
        new(FodmapGroup.Mannitol, "Blumenkohl", 60),
        new(FodmapGroup.Gos, "Kichererbsen", 80, FoodTraits.Legumes | FoodTraits.Chickpea),
        new(FodmapGroup.Fructans, "Brot", 35, FoodTraits.Gluten),
        new(FodmapGroup.Fructans, "Zwiebel", 10),
    ];

    /// <summary>The amounts of the three test days for a first-day amount: once, twice, three times.</summary>
    public static IReadOnlyList<int> Amounts(int firstDayGrams) => [.. Enumerable.Range(1, TestDays).Select(d => d * firstDayGrams)];

    /// <summary>Whether a list holds one amount per test day, each between 1 g and <see cref="ToleratedAmounts.MaxGrams"/>.</summary>
    public static bool ValidAmounts(IReadOnlyList<int>? grams) =>
        grams is { Count: TestDays } && grams.All(g => g is >= 1 and <= ToleratedAmounts.MaxGrams);

    /// <summary>The suggested foods the person may test: never one with an allergen or diet trait they avoid.</summary>
    public static IReadOnlyList<ReintroductionFood> Offered(IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var avoided = settings.EffectiveAvoid;
        return [.. Foods.Where(f => (f.Traits & avoided) == FoodTraits.None)];
    }

    /// <summary>
    /// Whether a typed food may be tested in a histamine test (stage 3): never one that carries an
    /// allergen or diet trait the person avoids without a threshold (an allergy is not tested at
    /// home, same rule as personal thresholds rule 2). FODMAP traits (fructose, sorbitol, mannitol,
    /// GOS, fructans) are an intolerance with an amount, not an allergy, and do not block. Unchecked
    /// allergens (<see cref="AllergensUnchecked"/>) block like a known one.
    /// </summary>
    /// <param name="settings">The person's settings.</param>
    /// <param name="traits">The food's stored traits (contains and may contain together).</param>
    /// <param name="gap">What the lists do not know about the food (ADR 0070).</param>
    public static bool Testable(IntoleranceSettings settings, FoodTraits traits, KnowledgeGap gap = KnowledgeGap.None)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (traits & NeverTested(settings)) == FoodTraits.None && !AllergensUnchecked(settings, gap);
    }

    /// <summary>
    /// Whether nobody checked the food for what this person avoids without a threshold: "not
    /// checked" is not "free of it", so such a food is no home test for them.
    /// </summary>
    public static bool AllergensUnchecked(IntoleranceSettings settings, KnowledgeGap gap)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return gap is KnowledgeGap.Unknown or KnowledgeGap.Allergens && NeverTested(settings) != FoodTraits.None;
    }

    private static FoodTraits NeverTested(IntoleranceSettings settings) => settings.EffectiveAvoid & ~FodmapTraits;

    /// <summary>The traits of all FODMAP groups (lactose is the lactose switch, not a trait).</summary>
    private static readonly FoodTraits FodmapTraits =
        FodmapPhases.Groups.Aggregate(FoodTraits.None, (all, group) => all | FodmapPhases.Trait(group));

    /// <summary>The offered food of a group with that name, or null.</summary>
    public static ReintroductionFood? Find(IntoleranceSettings settings, FodmapGroup group, string? name) =>
        Offered(settings).FirstOrDefault(f => f.Group == group && string.Equals(f.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The running test, or null when none runs: none was started, it was ended, it waited
    /// longer than <see cref="AbandonDays"/> for its next test meal, or its pause is over.
    /// </summary>
    /// <param name="entries">The person's diary, test entries included.</param>
    /// <param name="today">Today in the household's zone.</param>
    /// <param name="localDate">Date of a moment in the household's zone.</param>
    public static RunningTest? Current(IEnumerable<DiaryEntry> entries, DateOnly today, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var all = entries.ToList();
        if (all.Where(e => e is { Kind: DiaryKind.Test }).MaxBy(e => e.At) is not { EndedAt: null, DayGrams: { } grams } test || !ValidAmounts(grams))
        {
            return null;
        }

        var meals = all.Where(e => e.Kind == DiaryKind.Meal && e.TestId == test.Id).OrderBy(e => e.At).Take(TestDays).ToList();
        var quiet = all.Where(e => e.Kind == DiaryKind.NoComplaints).Select(e => localDate(e.At)).ToHashSet();
        var complaints = all.Where(e => e.Kind == DiaryKind.Complaint).ToList();
        var eaten = meals.ConvertAll(m => Outcome(m, complaints, quiet, localDate));
        var stopped = eaten.Contains(TestDayState.Stopped);
        var done = stopped || (eaten.Count == TestDays && !eaten.Contains(TestDayState.Open));
        var last = meals.LastOrDefault();
        var lastDay = last is null ? localDate(test.At) : localDate(last.At);
        if (done)
        {
            var pauseUntil = lastDay.AddDays(PauseDays);
            return today > pauseUntil ? null : new(test, Strip(grams, eaten, null), TestStep.Pause, eaten.Count, last?.At, pauseUntil);
        }

        if (lastDay.AddDays(AbandonDays) < today)
        {
            return null;
        }

        var (step, day) = (eaten.LastOrDefault(), last) switch
        {
            (TestDayState.Open, _) => (TestStep.Check, eaten.Count),
            (_, null) when localDate(test.At) > today => (TestStep.Waiting, 1),
            (_, { } meal) when localDate(meal.At) >= today => (TestStep.Tomorrow, eaten.Count + 1),
            _ => (TestStep.Eat, eaten.Count + 1),
        };
        return new(test, Strip(grams, eaten, step == TestStep.Eat ? day : null), step, day, last?.At, null);
    }

    /// <summary>What followed one test meal: the strongest complaints within <see cref="DiaryPatterns.Window"/>, else the day mark.</summary>
    private static TestDayState Outcome(DiaryEntry meal, List<DiaryEntry> complaints, HashSet<DateOnly> quiet, Func<DateTimeOffset, DateOnly> localDate)
    {
        var strength = complaints.Where(c => c.At >= meal.At && c.At <= meal.At + DiaryPatterns.Window).Select(c => c.Strength).DefaultIfEmpty(0).Max();
        return strength switch
        {
            >= StopStrength => TestDayState.Stopped,
            > 0 => TestDayState.Mild,
            _ when quiet.Contains(localDate(meal.At)) => TestDayState.NoComplaints,
            _ => TestDayState.Open,
        };
    }

    private static List<TestDay> Strip(IReadOnlyList<int> grams, List<TestDayState> eaten, int? due) =>
    [
        .. grams.Select((g, i) => new TestDay(i + 1, g, i < eaten.Count
            ? eaten[i]
            : (eaten.Contains(TestDayState.Stopped), i + 1 == due) switch
            {
                (true, _) => TestDayState.Skipped,
                (_, true) => TestDayState.Due,
                _ => TestDayState.Planned,
            })),
    ];
}
