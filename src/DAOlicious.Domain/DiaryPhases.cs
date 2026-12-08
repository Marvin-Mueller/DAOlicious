namespace DAOlicious.Domain;

/// <summary>The current phase of an elimination diet and since when.</summary>
/// <param name="Phase">The phase.</param>
/// <param name="Since">When it started.</param>
/// <param name="Diet">Which elimination diet it belongs to.</param>
public sealed record CurrentPhase(DietPhase Phase, DateTimeOffset Since, EliminationDiet Diet = EliminationDiet.Histamine)
{
    /// <summary>Day of the phase, counting the start day as day 1.</summary>
    public int Day(DateOnly today, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(localDate);
        return today.DayNumber - localDate(Since).DayNumber + 1;
    }
}

/// <summary>What a tested food did: how often it was tested and how often complaints followed.</summary>
/// <param name="Food">The tested food as typed or the recipe title.</param>
/// <param name="Tests">Test meals.</param>
/// <param name="WithComplaints">Of those, followed by complaints within <see cref="DiaryPatterns.Window"/>.</param>
public sealed record TestResult(string Food, int Tests, int WithComplaints);

/// <summary>Elimination diet phases in the diary (ADR 0025, stage 4): pure reading of entries.</summary>
public static class DiaryPhases
{
    /// <summary>Recommended length of the avoidance phase in days (from, to).</summary>
    public static readonly (int From, int To) AvoidanceDays = (10, 14);

    /// <summary>Recommended longest test phase in days.</summary>
    public const int TestingDays = 42;

    /// <summary>The phase of the latest phase entry, or null when none was started or the diet was ended.</summary>
    public static CurrentPhase? Current(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var latest = entries.Where(e => e.Kind == DiaryKind.Phase).MaxBy(e => e.At);
        return latest is { Phase: not DietPhase.None } ? new CurrentPhase(latest.Phase, latest.At, latest.Diet) : null;
    }

    /// <summary>Test meals by food (case ignored), in the order of the first test, with complaints afterwards.</summary>
    public static IReadOnlyList<TestResult> Tests(IEnumerable<DiaryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var all = entries.ToList();
        var followed = DiaryPatterns.ComplaintsAfter(all);
        return
        [
            .. all.Where(e => e is { Kind: DiaryKind.Meal, IsTest: true, Title: not null })
                .OrderBy(e => e.At)
                .GroupBy(e => e.Title!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new TestResult(
                    g.First().Title!.Trim(),
                    g.Count(),
                    g.Count(meal => followed(meal.At)))),
        ];
    }
}
