using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Dates and joined weekdays: "am 5.12.", "5. Dezember", "Mittwochabend".</summary>
internal sealed partial class SentenceTimes
{
    private const int LongestMonth = 31;

    /// <summary>"Am 5.12.", "am 5. Dezember", "December 5", "el 5": the last such day.</summary>
    private void Dates(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (!char.IsAsciiDigit(tokens[i][0]) || tokens.IsTaken(i) || tokens.Is(i + 1, words.Clock))
            {
                continue;
            }

            var twoWords = tokens.LengthAt(i - 2, words.DateLead) == 2 ? 2 : 0;
            var lead = tokens.LengthAt(i - 1, words.DateLead) == 1 ? 1 : twoWords;
            var isClock = lead == 0 && (tokens.LengthAt(i - 1, words.At) == 1 || tokens.LengthAt(i - 2, words.At) == 2);
            if (!isClock && Numeric(tokens, i, lead) is { } date)
            {
                AddDate(i - lead, date.End, date.Day, date.Month, date.Year);
                continue;
            }

            if (Whole(tokens[i]) is not (>= 1 and <= LongestMonth and var day))
            {
                continue;
            }

            var next = i + 1;
            while (tokens.Is(next, words.DateLinks))
            {
                next++;
            }

            var monthBefore = MonthAt(tokens, words, i - 1);
            var monthBehind = MonthAt(tokens, words, next);
            if (monthBefore > 0)
            {
                AddDate(i - 1, tokens.Is(i + 1, words.DateLinks) ? i + 1 : i, day, monthBefore, null);
            }
            else if (monthBehind > 0)
            {
                AddDate(i - lead, next, day, monthBehind, null);
            }
            else if (lead > 0)
            {
                AddDate(i - lead, next - 1, day, null, null);
            }
        }
    }

    /// <summary>"5.12.", "5.12.2026"; "um 5.12." is a clock time.</summary>
    private static (int Day, int Month, int? Year, int End)? Numeric(SentenceTokens tokens, int index, int lead)
    {
        var parts = tokens[index].Split('.');
        var isClosed = tokens.Before(index + 1).StartsWith('.', StringComparison.Ordinal) || (index + 1 == tokens.Count && tokens.EndsWithStop);
        if (parts.Length != 2 || (lead == 0 && !isClosed)
            || Whole(parts[0]) is not (>= 1 and <= LongestMonth and var day) || Whole(parts[1]) is not (>= 1 and <= 12 and var month))
        {
            return null;
        }

        var hasYear = string.Equals(tokens.Before(index + 1), ".", StringComparison.Ordinal) && tokens[index + 1].Length is 2 or 4 && Whole(tokens[index + 1]) is not null;
        int? year = hasYear ? Whole(tokens[index + 1])!.Value + (tokens[index + 1].Length == 2 ? 2000 : 0) : null;
        return (day, month, year, hasYear ? index + 1 : index);
    }

    private void AddDate(int start, int end, int day, int? month, int? year)
    {
        _mentions.Add(new Mention(start) { Day = today => LastDate(today, day, month, year) });
        _tokens.Take(start, end - start + 1);
    }

    /// <summary>Days from today to the last such date; the day itself when there is none ("31.2.").</summary>
    private static int LastDate(DateTime today, int day, int? month, int? year)
    {
        // Eight years hold every 29 February.
        for (var back = 0; back <= 8 * 12; back++)
        {
            var at = today.Date.AddDays(1 - today.Day).AddMonths(-back);
            if ((month is null || at.Month == month) && (year is null || at.Year == year) && day <= DateTime.DaysInMonth(at.Year, at.Month) && at.AddDays(day - 1) <= today.Date)
            {
                return -(int)(today.Date - at.AddDays(day - 1)).TotalDays;
            }
        }

        return 0;
    }

    private static int MonthAt(SentenceTokens tokens, DiaryWords words, int index) =>
        words.Months.FirstOrDefault(m => tokens.Is(index, m.Value)).Key;

    private static int? Whole(string word) =>
        int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>"Mittwochabend" is one word.</summary>
    private void JoinedWeekdays(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            foreach (var (weekday, names) in words.Weekdays)
            {
                var name = names.Select(DiaryWords.Fold).FirstOrDefault(n => tokens[i].Length > n.Length && tokens[i].StartsWith(n, StringComparison.Ordinal));
                var part = name is null ? null : words.Parts.FirstOrDefault(p => p.Day is null && p.Words.Any(w => string.Equals(DiaryWords.Fold(w), tokens[i][name.Length..], StringComparison.Ordinal)));
                if (part is not null)
                {
                    var isLast = IsLast(i - 1, words);
                    _mentions.Add(new Mention(i) { Day = today => -DaysSince(weekday, today, isLast), Hour = part.Hour });
                    tokens.Take(i, 1);
                }
            }
        }
    }
}
