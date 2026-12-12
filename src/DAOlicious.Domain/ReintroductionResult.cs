namespace DAOlicious.Domain;

/// <summary>The result a person chose at the end of a guided test (docs/plans/reintroduction.md, Design 5).</summary>
public enum TestOutcome
{
    /// <summary>No result chosen yet.</summary>
    None = 0,

    /// <summary>"Vertragen": the group is no longer avoided.</summary>
    Tolerated = 1,

    /// <summary>"Bis X g": the tested food is tolerated up to an amount; the group stays avoided for other foods.</summary>
    UpTo = 2,

    /// <summary>"Wenig davon ist okay": small amounts of the group count as fine (dosable groups and lactose only).</summary>
    SmallAmounts = 3,

    /// <summary>"Nicht vertragen": the group stays avoided.</summary>
    NotTolerated = 4,

    /// <summary>"Später nochmal testen": nothing changes.</summary>
    Retest = 5,
}

/// <summary>One result the person can choose; <see cref="Grams"/> only for <see cref="TestOutcome.UpTo"/>.</summary>
/// <param name="Outcome">The result.</param>
/// <param name="Grams">The amount of an "up to" result, else null.</param>
public sealed record TestChoice(TestOutcome Outcome, int? Grams = null);

/// <summary>A finished guided test with the result the person chose, for the list of finished tests.</summary>
/// <param name="Group">The FODMAP group.</param>
/// <param name="Food">The tested food (canonical name).</param>
/// <param name="Outcome">The chosen result.</param>
/// <param name="Grams">The amount of an "up to" result.</param>
/// <param name="At">When the result was chosen.</param>
public sealed record FinishedTest(FodmapGroup Group, string Food, TestOutcome Outcome, int? Grams, DateTimeOffset At);

/// <summary>
/// The result of a guided test (docs/plans/reintroduction.md, stage 2): which results fit what
/// happened, and what a result writes into the settings that already drive every traffic light
/// (ADR 0029 rule 2, personal thresholds). The app only suggests; the person picks, nothing
/// changes before that. Pure: settings in, settings out.
/// </summary>
public static class ReintroductionResult
{
    /// <summary>
    /// The results that fit the test in its pause, the suggested one first (Design 5): all days
    /// went well → "tolerated"; stopped on day 2 or 3 → "up to" the last amount that went well;
    /// stopped on day 1 → "not tolerated". Empty outside the pause.
    /// </summary>
    public static IReadOnlyList<TestChoice> Choices(RunningTest test, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(settings);
        if (test.Step != TestStep.Pause)
        {
            return [];
        }

        var stoppedOn = test.Days.FirstOrDefault(d => d.State == TestDayState.Stopped)?.Number;
        var small = OffersSmallAmounts(test.Test.TestGroup, settings) ? new TestChoice(TestOutcome.SmallAmounts) : null;
        TestChoice?[] choices = stoppedOn switch
        {
            null => [new(TestOutcome.Tolerated), new(TestOutcome.UpTo, test.Days[^1].Grams), new(TestOutcome.Retest)],
            1 => [new(TestOutcome.NotTolerated), new(TestOutcome.Retest)],
            { } day => [new(TestOutcome.UpTo, test.Days[day - 2].Grams), small, new(TestOutcome.NotTolerated), new(TestOutcome.Retest)],
        };
        return [.. choices.OfType<TestChoice>()];
    }

    /// <summary>Whether "small amounts are fine" would change anything: lactose with low-lactose foods avoided, or a dosable group not yet marked.</summary>
    public static bool OffersSmallAmounts(FodmapGroup group, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var trait = FodmapPhases.Trait(group);
        return group == FodmapGroup.Lactose
            ? settings.AvoidLowLactose
            : trait != FoodTraits.None && (trait & TraitDoseRule.Dosable) == trait && (settings.SmallAmountsFine & trait) == FoodTraits.None;
    }

    /// <summary>Whether a choice is one of <see cref="Choices"/> (a form can name any).</summary>
    public static bool Fits(RunningTest test, IntoleranceSettings settings, TestChoice choice) =>
        Choices(test, settings).Contains(choice);

    /// <summary>The settings after a result of a FODMAP test (Design 5, second table).</summary>
    public static IntoleranceSettings Apply(IntoleranceSettings settings, DiaryEntry test, TestChoice choice)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(choice);
        var group = test.TestGroup;
        return choice.Outcome switch
        {
            TestOutcome.Tolerated => FodmapPhases.WithResult(settings, group, tolerated: true),
            TestOutcome.UpTo when choice.Grams is { } grams => ToleratedAmounts.Add(settings, test.Title ?? "", grams),
            TestOutcome.SmallAmounts when group == FodmapGroup.Lactose => settings with { AvoidLowLactose = false },
            TestOutcome.SmallAmounts => settings with { SmallAmountsFine = settings.SmallAmountsFine | FodmapPhases.Trait(group) },
            TestOutcome.NotTolerated => FodmapPhases.WithResult(settings, group, tolerated: false),
            TestOutcome.None or TestOutcome.Retest or TestOutcome.UpTo => settings,
            _ => settings,
        };
    }

    /// <summary>
    /// "Rückgängig": the settings without the stored result of a test, back to how the test
    /// phase had them (the group avoided, no amount, no small amounts).
    /// </summary>
    public static IntoleranceSettings Undo(IntoleranceSettings settings, DiaryEntry test)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(test);
        var group = test.TestGroup;
        return test.Outcome switch
        {
            TestOutcome.Tolerated => FodmapPhases.WithResult(settings, group, tolerated: false),
            TestOutcome.UpTo => ToleratedAmounts.Remove(settings, test.Title ?? ""),
            TestOutcome.SmallAmounts when group == FodmapGroup.Lactose => settings with { AvoidLowLactose = true },
            TestOutcome.SmallAmounts => settings with { SmallAmountsFine = settings.SmallAmountsFine & ~FodmapPhases.Trait(group) },
            TestOutcome.None or TestOutcome.NotTolerated or TestOutcome.Retest => settings,
            _ => settings,
        };
    }

    /// <summary>The latest test with a chosen result per group, in <see cref="FodmapPhases.Groups"/> order.</summary>
    public static IReadOnlyList<FinishedTest> Finished(IEnumerable<DiaryEntry> tests)
    {
        ArgumentNullException.ThrowIfNull(tests);
        return
        [
            .. tests
                .Where(t => t is { Kind: DiaryKind.Test, Outcome: not TestOutcome.None, ResultAt: not null } && !string.IsNullOrWhiteSpace(t.Title))
                .GroupBy(t => t.TestGroup)
                .Select(g => g.MaxBy(t => t.ResultAt)!)
                .OrderBy(t => FodmapPhases.Groups.ToList().IndexOf(t.TestGroup))
                .Select(t => new FinishedTest(t.TestGroup, t.Title!, t.Outcome, t.ResultGrams, t.ResultAt!.Value)),
        ];
    }
}
