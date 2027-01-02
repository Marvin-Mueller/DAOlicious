using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Words for a day ahead (<c>data/ahead-words.json</c>), beside the lists of <see cref="DiaryWords"/>.</summary>
public sealed record AheadWords
{
    /// <summary>"Heute", "morgen", "übermorgen", keyed by the days from today.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Days { get; init; }

    /// <summary>Words before which a day word means something else ("am Morgen", "por la mañana").</summary>
    public required IReadOnlyList<string> NotDay { get; init; }

    /// <summary>"Nächsten", "kommenden" before a weekday.</summary>
    public required IReadOnlyList<string> Next { get; init; }

    /// <summary>"Übernächsten" before a weekday: a week later.</summary>
    public required IReadOnlyList<string> AfterNext { get; init; }

    /// <summary>"In" as in "in zwei Wochen".</summary>
    public required IReadOnlyList<string> In { get; init; }

    /// <summary>The calendar week after this one ("nächste Woche"), before or behind a weekday.</summary>
    public IReadOnlyList<string> NextWeek { get; init; } = [];

    /// <summary>Words that look back ("gestern", "letzten").</summary>
    public required IReadOnlyList<string> Past { get; init; }

    /// <summary>The words of a base language; German when there are none.</summary>
    public static AheadWords For(string? language) => SentenceWords<AheadWords>.For("ahead-words.json", language);
}

/// <summary>A day read from a sentence.</summary>
/// <param name="Day">The day.</param>
/// <param name="Hour">The hour a joined word names as well ("Samstagabend"), else null.</param>
/// <param name="IsWeekday">Named by its weekday alone, so said on that weekday it may mean a week later.</param>
/// <param name="IsNoDay">
/// The sentence names a day nothing can be planned for: a date that does not exist or is over
/// ("31.2.", "14.2.2026"), or a week without its day ("nächste Woche"). A guess would plan the wrong day.
/// </param>
internal sealed record SentenceDay(DateOnly Day, int? Hour = null, bool IsWeekday = false, bool IsNoDay = false);

/// <summary>
/// The day ahead a sentence names: "morgen", "am Samstag", "nächsten Freitag", "am 14.", "14.2.",
/// "14. Februar", "in zwei Wochen". A weekday or date is the next such day, today included. Fixed
/// words only, and the words it understood are taken, so a later reader does not count "14" again.
/// <see cref="SentenceTimes"/> is its counterpart for the diary and only looks back.
/// </summary>
internal static class SentenceDates
{
    private const int LongestMonth = 31;

    /// <summary>Further ahead nobody counts in days or weeks.</summary>
    private const int MostAhead = 366;

    /// <summary>The first day ahead the sentence names, or null.</summary>
    public static SentenceDay? Read(SentenceTokens tokens, DiaryWords words, AheadWords ahead, DateOnly today)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens.IsTaken(i))
            {
                continue;
            }

            if ((Date(tokens, words, i, today) ?? Counted(tokens, words, ahead, i, today) ?? Named(tokens, words, ahead, i, today)) is { } day)
            {
                return day;
            }
        }

        // A week that was left without its day.
        return Enumerable.Range(0, tokens.Count).Any(i => !tokens.IsTaken(i) && tokens.Is(i, ahead.NextWeek)) ? new(today, IsNoDay: true) : null;
    }

    /// <summary>Whether the sentence looks back ("gestern", "letzten Samstag"); "pasado mañana" does not.</summary>
    public static bool LooksBack(SentenceTokens tokens, AheadWords ahead) =>
        Enumerable.Range(0, tokens.Count).Any(i => tokens.Is(i, ahead.Past) && !ahead.Days.Values.Any(day => tokens.Is(i, day)));

    /// <summary>"14.2.", "14.2.2027", "14. Februar", "February 14", "am 14.".</summary>
    private static SentenceDay? Date(SentenceTokens tokens, DiaryWords words, int i, DateOnly today)
    {
        if (!char.IsAsciiDigit(tokens[i][0]) || tokens.Is(i + 1, words.Clock))
        {
            return null;
        }

        var parts = tokens[i].Split('.');
        if (parts.Length == 2 && !tokens[i].Contains(':', StringComparison.Ordinal))
        {
            // "19.30" after "um" is a clock time; a date ends with a stop or follows "am".
            var isClosed = tokens.Before(i + 1).StartsWith('.', StringComparison.Ordinal) || (i + 1 == tokens.Count && tokens.EndsWithStop);
            var lead = LeadBefore(tokens, words.DateLead, i);
            if ((!isClosed && lead == 0) || LeadBefore(tokens, words.At.Except(words.DateLead), i) > 0
                || Whole(parts[0]) is not (>= 1 and <= LongestMonth and var d) || Whole(parts[1]) is not (>= 1 and <= 12 and var m))
            {
                return null;
            }

            var hasYear = string.Equals(tokens.Before(i + 1), ".", StringComparison.Ordinal) && tokens[i + 1].Length is 2 or 4 && Whole(tokens[i + 1]) is not null;
            int? year = hasYear ? Whole(tokens[i + 1])!.Value + (tokens[i + 1].Length == 2 ? 2000 : 0) : null;
            return Take(tokens, i - lead, hasYear ? i + 1 : i, NextDate(today, d, m, year));
        }

        if (Whole(tokens[i]) is not (>= 1 and <= LongestMonth and var day))
        {
            return null;
        }

        var next = i + 1;
        while (tokens.Is(next, words.DateLinks))
        {
            next++;
        }

        var leadWords = LeadBefore(tokens, words.DateLead, i);
        if (MonthAt(tokens, words, i - 1) is > 0 and var before)
        {
            return Take(tokens, i - 1, tokens.Is(i + 1, words.DateLinks) ? i + 1 : i, NextDate(today, day, before, null));
        }

        if (MonthAt(tokens, words, next) is > 0 and var behind)
        {
            return Take(tokens, i - leadWords, next, NextDate(today, day, behind, null));
        }

        // "Am 14." needs its stop or a link ("on the 14th"): "am 7" may be a clock time.
        var isOrdinal = next > i + 1 || tokens.Before(i + 1).StartsWith('.', StringComparison.Ordinal) || (i + 1 == tokens.Count && tokens.EndsWithStop);
        return leadWords > 0 && isOrdinal ? Take(tokens, i - leadWords, next - 1, NextDate(today, day, null, null)) : null;
    }

    /// <summary>"In zwei Wochen", "in 3 Tagen".</summary>
    private static SentenceDay? Counted(SentenceTokens tokens, DiaryWords words, AheadWords ahead, int i, DateOnly today)
    {
        var lead = tokens.LengthAt(i, ahead.In);
        if (lead == 0 || Number(tokens, words, i + lead) is not { } count)
        {
            return null;
        }

        var unit = words.DayUnits.FirstOrDefault(u => tokens.Is(i + lead + 1, u.Value));
        return unit.Value is null || count * unit.Key is not (> 0 and <= MostAhead and var days)
            ? null
            : Take(tokens, i, i + lead + 1, today.AddDays(days));
    }

    /// <summary>"Morgen", "Samstag", "nächsten Samstag", "Samstagabend".</summary>
    private static SentenceDay? Named(SentenceTokens tokens, DiaryWords words, AheadWords ahead, int i, DateOnly today)
    {
        // The longest first: "übermorgen" holds "morgen".
        foreach (var (days, patterns) in ahead.Days.OrderByDescending(d => d.Key))
        {
            if (tokens.LengthAt(i, patterns) is > 0 and var length && !(days > 0 && tokens.Is(i - 1, ahead.NotDay)))
            {
                return Take(tokens, i, i + length - 1, today.AddDays(days));
            }
        }

        foreach (var (weekday, names) in words.Weekdays)
        {
            var joined = names.Select(DiaryWords.Fold).FirstOrDefault(n => tokens[i].Length > n.Length && tokens[i].StartsWith(n, StringComparison.Ordinal));
            var part = joined is null ? null : words.Parts.FirstOrDefault(p => p.Day is null && p.Words.Any(w => string.Equals(DiaryWords.Fold(w), tokens[i][joined.Length..], StringComparison.Ordinal)));
            if (!tokens.Is(i, names) && part is null)
            {
                continue;
            }

            var coming = (weekday - (int)today.DayOfWeek + 7) % 7;
            if (InNextWeek(tokens, ahead, i) is var (first, last))
            {
                // "Samstag nächste Woche": the Saturday of the calendar week after this one.
                var monday = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7 is > 0 and var until ? until : 7;
                return Take(tokens, first, last, today.AddDays(monday + ((weekday + 6) % 7))) with { Hour = part?.Hour };
            }

            // "Samstag in einer Woche": so many weeks after the coming one.
            if (Counted(tokens, words, ahead, i + 1, today) is { } later && (later.Day.DayNumber - today.DayNumber) % 7 == 0)
            {
                tokens.Take(i, 1);
                return new(later.Day.AddDays(coming), part?.Hour);
            }

            var weeks = tokens.Is(i - 1, ahead.AfterNext) ? 1 : 0;
            var start = weeks > 0 || tokens.Is(i - 1, ahead.Next) ? i - 1 : i;
            return Take(tokens, start, i, today.AddDays(coming + (7 * weeks))) with { Hour = part?.Hour, IsWeekday = true };
        }

        return null;
    }

    /// <summary>The words from a "next week" before the weekday at <paramref name="i"/> or behind it, through the weekday.</summary>
    private static (int First, int Last)? InNextWeek(SentenceTokens tokens, AheadWords ahead, int i)
    {
        if (tokens.LengthAt(i + 1, ahead.NextWeek) is > 0 and var behind)
        {
            return (i, i + behind);
        }

        foreach (var length in Enumerable.Range(1, 4))
        {
            if (tokens.LengthAt(i - length, ahead.NextWeek) == length)
            {
                return (i - length, i);
            }
        }

        return null;
    }

    private static SentenceDay Take(SentenceTokens tokens, int start, int end, DateOnly? day)
    {
        tokens.Take(start, end - start + 1);
        return day is { } date ? new(date) : new(default, IsNoDay: true);
    }

    /// <summary>How many words of a lead ("am", "on the") stand right before a word.</summary>
    private static int LeadBefore(SentenceTokens tokens, IEnumerable<string> leads, int index) =>
        Math.Max(tokens.LengthAt(index - 2, leads) == 2 ? 2 : 0, tokens.LengthAt(index - 1, leads) == 1 ? 1 : 0);

    /// <summary>The next such date from today on; null when there is none ("31.2.", a year that is over).</summary>
    private static DateOnly? NextDate(DateOnly today, int day, int? month, int? year)
    {
        // Eight years hold every 29 February.
        for (var ahead = 0; ahead <= 8 * 12; ahead++)
        {
            var first = new DateOnly(today.Year, today.Month, 1).AddMonths(ahead);
            if ((month is null || first.Month == month) && (year is null || first.Year == year)
                && day <= DateTime.DaysInMonth(first.Year, first.Month) && first.AddDays(day - 1) >= today)
            {
                return first.AddDays(day - 1);
            }
        }

        return null;
    }

    private static int MonthAt(SentenceTokens tokens, DiaryWords words, int index) =>
        words.Months.FirstOrDefault(m => tokens.Is(index, m.Value)).Key;

    /// <summary>A whole number at a word, as digits or as a word.</summary>
    internal static int? Number(SentenceTokens tokens, DiaryWords words, int index)
    {
        if (Whole(tokens[index]) is { } digits)
        {
            return digits;
        }

        foreach (var (value, names) in words.Numbers)
        {
            if (tokens.Is(index, names) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return number;
            }
        }

        return null;
    }

    internal static int? Whole(string word) =>
        int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
