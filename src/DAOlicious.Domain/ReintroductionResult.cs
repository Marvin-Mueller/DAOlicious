namespace DAOlicious.Domain;

/// <summary>The result a person chose at the end of a guided test (docs/features/reintroduction.md, Design 5).</summary>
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
/// What a result replaced in the settings, kept on the test entry so "Rückgängig" restores
/// exactly that and never drops a setting the person had before the test.
/// </summary>
/// <param name="Avoided">Whether the group was avoided.</param>
/// <param name="Listed">Whether the tested food was on the "tolerates" list.</param>
/// <param name="Grams">The amount the tested food had there, if any.</param>
/// <param name="Refused">Whether the tested food was on the "does not tolerate" list (single-food tests).</param>
/// <param name="Others">Other words for the same food on either list (another spelling, a plural), which the result replaced too; null = none.</param>
public sealed record TestPrior(bool Avoided, bool Listed = false, int? Grams = null, bool Refused = false, IReadOnlyList<PriorWord>? Others = null);

/// <summary>One of <see cref="TestPrior.Others"/>, in the person's own spelling.</summary>
/// <param name="Word">The word as it was listed.</param>
/// <param name="Grams">The amount it had on the "tolerates" list, if any.</param>
/// <param name="Refused">Whether it was on the "does not tolerate" list instead of "tolerates".</param>
public sealed record PriorWord(string Word, int? Grams = null, bool Refused = false);

/// <summary>
/// The result of a guided test (docs/features/reintroduction.md, stage 2): which results fit what
/// happened, and what a result writes into the settings that already drive every traffic light
/// (ADR 0029 rule 2, personal thresholds). The app only suggests; the person picks, nothing
/// changes before that. Pure: settings in, settings out.
/// </summary>
public static class ReintroductionResult
{
    /// <summary>
    /// The results that fit the test in its pause, the suggested one first (Design 5): all days
    /// went well → "tolerated"; stopped on day 2 or 3 → "up to" the last amount that went well;
    /// stopped on day 1 → "not tolerated". A test with a marked day (stage 4,
    /// <see cref="ReintroductionDayCheck.MarkedDays"/>) suggests "test again later" instead:
    /// something else may have shaped that day. Empty outside the pause.
    /// </summary>
    /// <param name="test">The test in its pause.</param>
    /// <param name="settings">The person's settings.</param>
    /// <param name="marked">Whether one of its test days carries a day mark.</param>
    public static IReadOnlyList<TestChoice> Choices(RunningTest test, IntoleranceSettings settings, bool marked = false)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(settings);
        if (test.Step != TestStep.Pause)
        {
            return [];
        }

        var stoppedOn = test.Days.FirstOrDefault(d => d.State == TestDayState.Stopped)?.Number;
        var small = OffersSmallAmounts(test.Test.TestGroup, settings) ? new TestChoice(TestOutcome.SmallAmounts) : null;

        // "Bis X g" would change nothing for a food on the "does not tolerate" list (that experience wins);
        // a single-food test is itself the newer experience of that food, so its result replaces the exact
        // entry, but not a broader word that still covers the food (then "Vertragen" changes nothing either).
        var single = test.Test.TestGroup == FodmapGroup.None;
        var stillRefused = single && ReintroductionFoodResult.StillRefusedBy(settings, test.Test.Title) is not null;
        var noUpTo = stillRefused || (!single && settings.DoesNotTolerate(test.Test.Title));
        TestChoice? UpTo(int grams)
        {
            return noUpTo ? null : new TestChoice(TestOutcome.UpTo, grams);
        }

        TestChoice?[] choices = stoppedOn switch
        {
            null => [stillRefused ? null : new(TestOutcome.Tolerated), UpTo(test.Days[^1].Grams), new(TestOutcome.Retest)],
            1 => [new(TestOutcome.NotTolerated), new(TestOutcome.Retest)],
            { } day => [UpTo(test.Days[day - 2].Grams), small, new(TestOutcome.NotTolerated), new(TestOutcome.Retest)],
        };
        var fitting = choices.OfType<TestChoice>().ToList();
        return marked ? [.. fitting.OrderByDescending(c => c.Outcome == TestOutcome.Retest)] : fitting;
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
    public static bool Fits(RunningTest test, IntoleranceSettings settings, TestChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return Choices(test, settings).Contains(choice);
    }

    /// <summary>The settings after a result of a FODMAP test (Design 5, second table).</summary>
    public static IntoleranceSettings Apply(IntoleranceSettings settings, DiaryEntry test, TestChoice choice)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(choice);
        var group = test.TestGroup;
        return choice.Outcome switch
        {
            _ when group == FodmapGroup.None => ReintroductionFoodResult.Apply(settings, test.Title ?? "", choice),
            TestOutcome.Tolerated => FodmapPhases.WithResult(settings, group, tolerated: true),
            TestOutcome.UpTo when choice.Grams is { } grams => ToleratedAmounts.Add(settings, test.Title ?? "", grams),
            TestOutcome.SmallAmounts when group == FodmapGroup.Lactose => settings with { AvoidLowLactose = false },
            TestOutcome.SmallAmounts => settings with { SmallAmountsFine = settings.SmallAmountsFine | FodmapPhases.Trait(group) },
            TestOutcome.NotTolerated => FodmapPhases.WithResult(settings, group, tolerated: false),
            TestOutcome.None or TestOutcome.Retest or TestOutcome.UpTo => settings,
            _ => settings,
        };
    }

    /// <summary>What <see cref="Apply"/> is about to replace, for <see cref="Undo"/>.</summary>
    public static TestPrior Prior(IntoleranceSettings settings, DiaryEntry test)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(test);
        var word = TasteRule.Clean([test.Title ?? ""]);
        var listed = word.Count == 1 && (settings.Tolerated ?? []).Any(t => string.Equals(t, word[0], StringComparison.OrdinalIgnoreCase));
        int? grams = null;
        if (listed && settings.ToleratedUpTo?.FirstOrDefault(e => string.Equals(e.Key, word[0], StringComparison.OrdinalIgnoreCase)) is { Key: not null } entry)
        {
            grams = entry.Value;
        }

        var refused = word.Count == 1 && (settings.NotTolerated ?? []).Any(t => string.Equals(t, word[0], StringComparison.OrdinalIgnoreCase));
        return new TestPrior(
            FodmapPhases.Avoids(settings, test.TestGroup), listed, grams, refused,
            word.Count == 1 && OtherWords(settings, word[0]) is { Count: > 0 } others ? others : null);
    }

    private static List<PriorWord> OtherWords(IntoleranceSettings settings, string food)
    {
        bool Other(string word)
        {
            return !string.Equals(word, food, StringComparison.OrdinalIgnoreCase);
        }

        return
        [
            .. (settings.Tolerated ?? []).Where(t => Other(t) && TasteRule.MatchesWhole(t, food)).Select(t => new PriorWord(t, settings.UpTo(t))),
            .. (settings.NotTolerated ?? []).Where(t => Other(t) && TasteRule.MatchesWhole(t, food)).Select(t => new PriorWord(t, Refused: true)),
        ];
    }

    /// <summary>
    /// "Rückgängig": the settings without the stored result of a test, back to what the result
    /// replaced (<see cref="DiaryEntry.Prior"/>): the group avoided or not as before, the tested
    /// food with the amount it had before (or off the list), small amounts off again.
    /// </summary>
    public static IntoleranceSettings Undo(IntoleranceSettings settings, DiaryEntry test)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(test);
        var group = test.TestGroup;
        var prior = test.Prior ?? new TestPrior(Avoided: true);
        return test.Outcome switch
        {
            _ when group == FodmapGroup.None => ReintroductionFoodResult.Undo(settings, test.Title ?? "", test.Outcome, prior),
            TestOutcome.Tolerated or TestOutcome.NotTolerated => FodmapPhases.WithResult(settings, group, tolerated: !prior.Avoided),
            TestOutcome.UpTo => RestoreWord(settings, test.Title ?? "", prior),
            TestOutcome.SmallAmounts when group == FodmapGroup.Lactose => settings with { AvoidLowLactose = true },
            TestOutcome.SmallAmounts => settings with { SmallAmountsFine = settings.SmallAmountsFine & ~FodmapPhases.Trait(group) },
            TestOutcome.None or TestOutcome.Retest => settings,
            _ => settings,
        };
    }

    /// <summary>
    /// Whether a finished test still describes the group's state, so the group row can show it:
    /// a real result (not "test again later") that agrees with whether the group is avoided now.
    /// </summary>
    public static bool Agrees(FinishedTest test, bool avoided)
    {
        ArgumentNullException.ThrowIfNull(test);
        return test.Outcome switch
        {
            TestOutcome.Tolerated => !avoided,
            TestOutcome.UpTo or TestOutcome.SmallAmounts or TestOutcome.NotTolerated => avoided,
            TestOutcome.None or TestOutcome.Retest => false,
            _ => false,
        };
    }

    /// <summary>Takes the tested food off the "tolerates" list and puts back what the list said about it before.</summary>
    internal static IntoleranceSettings RestoreWord(IntoleranceSettings settings, string word, TestPrior prior)
    {
        var without = ToleratedAmounts.Remove(settings, word);
        var restored = prior.Listed ? ToleratedAmounts.Restore(without, word, prior.Grams) : without;
        return (prior.Others ?? []).Where(o => !o.Refused).Aggregate(restored, (s, o) => ToleratedAmounts.Restore(s, o.Word, o.Grams));
    }

    /// <summary>
    /// The latest test with a chosen result per group, in <see cref="FodmapPhases.Groups"/> order;
    /// like <see cref="FodmapPhases.Results"/> only results chosen since the latest low FODMAP avoidance start.
    /// </summary>
    /// <param name="entries">The person's diary: tests and phase entries.</param>
    public static IReadOnlyList<FinishedTest> Finished(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var start = FodmapPhases.CycleStart(all);
        return
        [
            .. all
                .Where(t => t is { Kind: DiaryKind.Test, Outcome: not TestOutcome.None, ResultAt: { } at } && at >= start && t.TestGroup != FodmapGroup.None && !string.IsNullOrWhiteSpace(t.Title))
                .GroupBy(t => t.TestGroup)
                .Select(g => g.MaxBy(t => t.ResultAt)!)
                .OrderBy(t => FodmapPhases.Groups.ToList().IndexOf(t.TestGroup))
                .Select(t => new FinishedTest(t.TestGroup, t.Title!, t.Outcome, t.ResultGrams, t.ResultAt!.Value)),
        ];
    }
}
