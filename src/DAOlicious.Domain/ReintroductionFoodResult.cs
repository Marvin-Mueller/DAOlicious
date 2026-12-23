namespace DAOlicious.Domain;

/// <summary>A finished single-food test with the result the person chose (histamine tests).</summary>
/// <param name="Food">The tested food (canonical name).</param>
/// <param name="Outcome">The chosen result.</param>
/// <param name="Grams">The amount of an "up to" result.</param>
/// <param name="At">When the result was chosen.</param>
public sealed record FinishedFoodTest(string Food, TestOutcome Outcome, int? Grams, DateTimeOffset At);

/// <summary>
/// The result of a single-food test (docs/features/reintroduction.md, stage 3, Design 5, column
/// "single food"): it goes onto the person's own lists, the same ones the person page edits.
/// The test is the newest experience of that food, so its result replaces what the lists said:
/// "Vertragen" puts the word on "tolerates" without an amount, "Bis X g" with the amount, "Nicht
/// vertragen" on "does not tolerate"; each takes the word off the other list. Pure.
/// </summary>
public static class ReintroductionFoodResult
{
    /// <summary>The settings after the result of a single-food test.</summary>
    /// <param name="settings">The person's settings.</param>
    /// <param name="food">The tested food (canonical name).</param>
    /// <param name="choice">The chosen result.</param>
    public static IntoleranceSettings Apply(IntoleranceSettings settings, string food, TestChoice choice)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(food);
        ArgumentNullException.ThrowIfNull(choice);
        var word = TasteRule.Clean([food]);
        return choice.Outcome switch
        {
            _ when word.Count != 1 => settings,
            TestOutcome.Tolerated or TestOutcome.UpTo when StillRefusedBy(settings, word[0]) is not null => settings,
            TestOutcome.Tolerated => Tolerated(Unrefused(settings, word[0]), word[0]),
            TestOutcome.UpTo when choice.Grams is { } grams => ToleratedAmounts.Add(Unrefused(settings, word[0]), word[0], grams),
            TestOutcome.NotTolerated => Refused(ToleratedAmounts.WithoutFood(settings, word[0]), word[0]),
            TestOutcome.None or TestOutcome.Retest or TestOutcome.SmallAmounts or TestOutcome.UpTo => settings,
            _ => settings,
        };
    }

    /// <summary>
    /// The broader "does not tolerate" word that still covers the tested food once the test's own
    /// word is gone in every spelling and plural (e.g. "tomate" for a test of "Tomatenmark", <see cref="TasteRule.MatchesFood"/>),
    /// or null. The test result never drops such a word: it says more than the one food, so
    /// "Vertragen" and "Bis X g" would change nothing and are not offered.
    /// </summary>
    /// <param name="settings">The person's settings.</param>
    /// <param name="food">The tested food (canonical name).</param>
    public static string? StillRefusedBy(IntoleranceSettings settings, string? food)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var word = TasteRule.Clean([food ?? ""]);
        return word.Count != 1
            ? null
            : Unrefused(settings, word[0]).NotTolerated?.FirstOrDefault(t => TasteRule.MatchesFood(t, word[0]));
    }

    /// <summary>"Rückgängig": both lists back to what the result replaced (<see cref="TestPrior"/>).</summary>
    /// <param name="settings">The person's settings.</param>
    /// <param name="food">The tested food (canonical name).</param>
    /// <param name="outcome">The result that is taken back.</param>
    /// <param name="prior">What the result replaced.</param>
    public static IntoleranceSettings Undo(IntoleranceSettings settings, string food, TestOutcome outcome, TestPrior prior)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(food);
        ArgumentNullException.ThrowIfNull(prior);
        if (outcome is not (TestOutcome.Tolerated or TestOutcome.UpTo or TestOutcome.NotTolerated))
        {
            return settings;
        }

        var withoutResult = settings with { NotTolerated = NoneAsNull([.. (settings.NotTolerated ?? []).Where(t => !string.Equals(t, food.Trim(), StringComparison.OrdinalIgnoreCase))]) };
        var restored = ReintroductionResult.RestoreWord(withoutResult, food, prior);
        IEnumerable<string> refused = [.. prior.Refused ? [food] : (string[])[], .. (prior.Others ?? []).Where(o => o.Refused).Select(o => o.Word)];
        return refused.Aggregate(restored, Refused);
    }

    /// <summary>
    /// The latest result per food since the latest histamine avoidance start, newest first; only
    /// real results ("test again later" is no result). A result goes once a newer one replaced its
    /// word on the lists, also in another spelling (<see cref="Apply"/>).
    /// </summary>
    /// <param name="entries">The person's diary: tests and phase entries.</param>
    public static IReadOnlyList<FinishedFoodTest> Finished(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var start = all
            .Where(e => e is { Kind: DiaryKind.Phase, Phase: DietPhase.Avoidance, Diet: EliminationDiet.Histamine })
            .MaxBy(e => e.At)?.At ?? DateTimeOffset.MinValue;
        var results = all
            .Where(t => t is { Kind: DiaryKind.Test, TestGroup: FodmapGroup.None, Outcome: not (TestOutcome.None or TestOutcome.Retest), ResultAt: { } at } && at >= start && !string.IsNullOrWhiteSpace(t.Title))
            .OrderByDescending(t => t.ResultAt)
            .Select(t => new FinishedFoodTest(t.Title!.Trim(), t.Outcome, t.ResultGrams, t.ResultAt!.Value))
            .ToList();
        return [.. results.Where((older, i) => !results.Take(i).Any(newer => TasteRule.MatchesWhole(older.Food, newer.Food)))];
    }

    private static IntoleranceSettings Tolerated(IntoleranceSettings settings, string word)
    {
        var without = ToleratedAmounts.WithoutFood(settings, word);
        return without with { Tolerated = TasteRule.Clean([.. without.Tolerated ?? [], word]) };
    }

    private static IntoleranceSettings Unrefused(IntoleranceSettings settings, string word) =>
        settings with { NotTolerated = NoneAsNull([.. (settings.NotTolerated ?? []).Where(t => !TasteRule.MatchesWhole(t, word))]) };

    private static IntoleranceSettings Refused(IntoleranceSettings settings, string word) =>
        settings with { NotTolerated = NoneAsNull([.. TasteRule.Clean([.. settings.NotTolerated ?? [], word])]) };

    private static List<string>? NoneAsNull(List<string> words) => words.Count == 0 ? null : words;
}
