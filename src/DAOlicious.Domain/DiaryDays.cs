namespace DAOlicious.Domain;

/// <summary>
/// Day marks of the diary (docs/plans/diary-cofactors.md): which days a person marked with
/// something else that played a part (alcohol, painkillers, exercise, period, stress, sick), and
/// which meals they leave out of the counting. Pure: a meal is left out when its own day is
/// marked, or when a complaint that followed it within <see cref="DiaryPatterns.Window"/> falls
/// on a marked day (the window can cross midnight). The marks never change a verdict.
/// </summary>
public static class DiaryDays
{
    /// <summary>The marked days of one person's entries with their factors (the newest mark of a day wins).</summary>
    /// <param name="entries">One person's diary entries (any order).</param>
    /// <param name="localDate">Day of a moment in the household's zone.</param>
    public static IReadOnlyDictionary<DateOnly, DayFactors> Marked(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var marked = new Dictionary<DateOnly, DayFactors>();
        foreach (var mark in entries.Where(e => e.Kind == DiaryKind.DayMark && e.Factors != DayFactors.None).OrderBy(e => e.At))
        {
            marked[localDate(mark.At)] = mark.Factors;
        }

        return marked;
    }

    /// <summary>
    /// For a meal's time, the marked day that leaves it out: its own day when marked, else the day
    /// of the first complaint within the window after it that falls on a marked day; null when it counts.
    /// </summary>
    /// <param name="entries">One person's diary entries (any order).</param>
    /// <param name="localDate">Day of a moment in the household's zone.</param>
    public static Func<DateTimeOffset, DateOnly?> MarkedDayOf(IEnumerable<DiaryEntry> entries, Func<DateTimeOffset, DateOnly> localDate)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(localDate);
        var all = entries.ToList();
        var marked = Marked(all, localDate);
        if (marked.Count == 0)
        {
            return _ => null;
        }

        var complaints = all.Where(e => e.Kind == DiaryKind.Complaint).Select(e => e.At).Order().ToList();
        return at =>
        {
            var day = localDate(at);
            if (marked.ContainsKey(day))
            {
                return day;
            }

            foreach (var complaint in complaints.Where(c => c >= at && c <= at + DiaryPatterns.Window))
            {
                if (marked.ContainsKey(localDate(complaint)))
                {
                    return localDate(complaint);
                }
            }

            return null;
        };
    }

    /// <summary>How often each factor was marked, in display order (factors never marked are left out).</summary>
    public static IReadOnlyList<(DayFactors Factor, int Days)> Counts(IReadOnlyDictionary<DateOnly, DayFactors> marked)
    {
        ArgumentNullException.ThrowIfNull(marked);
        return
        [
            .. DiaryEntry.FactorKinds
                .Select(f => (Factor: f, Days: marked.Values.Count(v => v.HasFlag(f))))
                .Where(c => c.Days > 0),
        ];
    }
}
