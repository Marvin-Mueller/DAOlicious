using DAOlicious.Domain;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Diary;

/// <summary>One row of a diary day: an entry, or an answer to "Tolerated it?" on a recipe.</summary>
/// <param name="Time">Local time; null when only the day is known.</param>
/// <param name="Entry">The diary entry, or null for an answer.</param>
/// <param name="Tried">The answer, or null for an entry.</param>
/// <param name="RecipeId">Recipe of the answer.</param>
/// <param name="TriedTitle">Title of that recipe.</param>
public sealed record DiaryRow(DateTime? Time, DiaryEntry? Entry, TriedEntry? Tried = null, string? RecipeId = null, string? TriedTitle = null);

/// <summary>One day of the timeline.</summary>
/// <param name="Date">The day.</param>
/// <param name="Rows">Its rows, newest first.</param>
/// <param name="Unknown">The day has meals but no entry about complaints: offer "without complaints".</param>
/// <param name="Marks">What else played a part that day (docs/plans/diary-cofactors.md).</param>
public sealed record DiaryDay(DateOnly Date, IReadOnlyList<DiaryRow> Rows, bool Unknown = false, DayFactors Marks = DayFactors.None);

/// <summary>A person's diary by day, newest first: the same on the web page and in the app.</summary>
/// <param name="Days">The days from the asked one on.</param>
/// <param name="HasOlder">Earlier days are left out.</param>
/// <param name="Mood">What today's entries say.</param>
public sealed record DiaryTimeline(IReadOnlyList<DiaryDay> Days, bool HasOlder, DiaryMood Mood)
{
    /// <summary>How many days show before "earlier entries".</summary>
    public const int RecentDays = 30;

    /// <summary>Puts one person's entries and answers on their days.</summary>
    /// <param name="entries">The person's diary entries (any order).</param>
    /// <param name="answers">Rows of the answers to "Tolerated it?" with their day.</param>
    /// <param name="today">The reader's today.</param>
    /// <param name="all">Also the days before the last <see cref="RecentDays"/>.</param>
    /// <param name="toLocal">Local time of a moment.</param>
    public static DiaryTimeline Of(
        IReadOnlyList<DiaryEntry> entries, IReadOnlyList<(DateOnly Day, DiaryRow Row)> answers, DateOnly today, bool all, Func<DateTimeOffset, DateTime> toLocal)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(answers);
        ArgumentNullException.ThrowIfNull(toLocal);

        // Marks have no row of their own, they belong to the day row.
        var rows = entries
            .Where(e => e.Kind != DiaryKind.DayMark)
            .Select(e => (Day: LocalDate(e.At), Row: new DiaryRow(e.Kind == DiaryKind.NoComplaints ? null : toLocal(e.At), e)))
            .Concat(answers)
            .ToLookup(r => r.Day, r => r.Row);
        var marks = DiaryDays.Marked(entries, LocalDate);
        var recorded = DiaryPatterns.RecordedDays(entries, LocalDate);

        // Once the diary has anything, today shows even without entries, so it can be marked before a meal is logged.
        var dates = rows.Select(r => r.Key).Concat(marks.Keys).ToHashSet();
        if (entries.Count > 0 || answers.Count > 0)
        {
            _ = dates.Add(today);
        }

        var since = all ? DateOnly.MinValue : today.AddDays(-RecentDays);
        return new(
            [.. dates.Where(d => d >= since).OrderDescending().Select(d => new DiaryDay(
                d,
                [.. rows[d].OrderByDescending(r => r.Entry?.Kind == DiaryKind.NoComplaints).ThenByDescending(r => r.Time ?? DateTime.MaxValue)],
                !recorded.Contains(d) && rows[d].Any(r => r.Entry?.Kind == DiaryKind.Meal),
                marks.GetValueOrDefault(d)))],
            dates.Any(d => d < since),
            MoodOf(entries, today, LocalDate));

        DateOnly LocalDate(DateTimeOffset at)
        {
            return DateOnly.FromDateTime(toLocal(at));
        }
    }

    /// <summary>What a day's entries say. A complaint that day wins over "Ohne Beschwerden" logged earlier the same day.</summary>
    public static DiaryMood MoodOf(IEnumerable<DiaryEntry> entries, DateOnly day, Func<DateTimeOffset, DateOnly> localDate)
    {
        var kinds = entries.Where(e => localDate(e.At) == day).Select(e => e.Kind).ToHashSet();
        return (kinds.Contains(DiaryKind.Complaint), kinds.Contains(DiaryKind.NoComplaints)) switch
        {
            (true, _) => DiaryMood.Complaints,
            (_, true) => DiaryMood.Good,
            _ => DiaryMood.Unknown,
        };
    }
}
