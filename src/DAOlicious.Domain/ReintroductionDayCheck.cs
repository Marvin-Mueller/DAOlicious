namespace DAOlicious.Domain;

/// <summary>A test day whose outcome something else may have shaped (a day mark on it).</summary>
/// <param name="Day">Test day 1 to 3.</param>
/// <param name="Factors">What was marked on that day.</param>
public sealed record TestDayMark(int Day, DayFactors Factors);

/// <summary>
/// Day marks and start suggestions around a guided test (docs/features/reintroduction.md, stage 4).
/// A test day the person marked (alcohol, painkillers, period, ...) says less about the food, so
/// the result block suggests testing again; the histamine start sheet suggests foods from the
/// person's own diary. Pure: entries in, answers out.
/// </summary>
public static class ReintroductionDayCheck
{
    /// <summary>The most start suggestions the sheet shows.</summary>
    public const int MaxSuggestions = 4;

    /// <summary>
    /// The test days of a test that carry a day mark: the test meal's own day, or the day of a
    /// complaint within <see cref="DiaryPatterns.Window"/> after it (the same rule that leaves a meal
    /// out of the counting, <see cref="DiaryDays.MarkedDayOf"/>).
    /// </summary>
    /// <param name="test">The test entry.</param>
    /// <param name="entries">The person's diary entries.</param>
    /// <param name="localDate">Day of a moment in the household's zone.</param>
    public static IReadOnlyList<TestDayMark> MarkedDays(DiaryEntry test, IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var all = entries.ToList();
        var marked = DiaryDays.Marked(all, localDate);
        if (marked.Count == 0)
        {
            return [];
        }

        var markedDayOf = DiaryDays.MarkedDayOf(all, localDate);
        return
        [
            .. all.Where(e => e.Kind == DiaryKind.Meal && e.TestId == test.Id)
                .OrderBy(e => e.At)
                .Take(Reintroduction.TestDays)
                .Select((meal, i) => (Day: i + 1, Marked: markedDayOf(meal.At)))
                .Where(d => d.Marked is not null)
                .Select(d => new TestDayMark(d.Day, marked[d.Marked!.Value])),
        ];
    }

    /// <summary>
    /// Foods to suggest for the next histamine test, best first and without repeats: words on the
    /// "does not tolerate" list (a re-test is the common case), then foods the diary hints found
    /// before complaints more often, then foods of meals marked as a test by hand that no guided
    /// test has a result for yet. The caller keeps only names the recipes know and shows
    /// <see cref="MaxSuggestions"/>.
    /// </summary>
    /// <param name="settings">The person's settings.</param>
    /// <param name="suspects">Foods of the diary hints, most telling first.</param>
    /// <param name="entries">The person's diary, test entries included.</param>
    public static IReadOnlyList<string> StartSuggestions(IntoleranceSettings settings, IEnumerable<string> suspects, IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(suspects);
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var done = ReintroductionFoodResult.Finished(all).Select(f => f.Food).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var marked = all
            .Where(e => e is { Kind: DiaryKind.Meal, IsTest: true, TestId: null })
            .OrderByDescending(e => e.At)
            .Select(e => e.Title ?? "");
        return
        [
            .. (settings.NotTolerated ?? [])
                .Concat(suspects.Where(s => !settings.DoesNotTolerate(s)))
                .Concat(marked.Where(m => !done.Contains(m.Trim())))
                .Select(w => w.Trim())
                .Where(w => w.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }
}
