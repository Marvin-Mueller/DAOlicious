using System.Globalization;

namespace DAOlicious.Data;

/// <summary>Finding the times: "gestern", "um 3", "vor zwei Tagen", "nach dem Abendessen".</summary>
internal sealed partial class SentenceTimes
{
    /// <summary>The diary keeps longer than that, but nobody counts further back in days.</summary>
    private const double MostDays = 31;

    /// <summary>"Letzte Woche" in the list of days.</summary>
    private const int LastWeek = -7;

    /// <summary>Longer ago is no diary entry of today or yesterday any more.</summary>
    private const double MostHours = 72;

    /// <summary>Finds every time in the sentence and takes its words.</summary>
    public static SentenceTimes Read(SentenceTokens tokens, DiaryWords words)
    {
        var times = new SentenceTimes(tokens);
        times.DaysAgo(tokens, words);
        times.Dates(tokens, words);
        times.JoinedWeekdays(tokens, words);
        times.Amounts(tokens, words);
        times.Clocks(tokens, words);
        times.Add(tokens.Find(words.Now), i => new Mention(i) { Ago = TimeSpan.Zero });
        foreach (var part in words.Parts.Where(p => p.Day is not null))
        {
            times.Add(tokens.Find(part.Words), i => new Mention(i) { Hour = part.Hour, Day = _ => part.Day!.Value });
        }

        // The longest first: "day before yesterday" holds "yesterday".
        foreach (var (days, patterns) in words.Days.OrderByDescending(d => d.Value.Max(p => p.Length)))
        {
            times.Add(tokens.Find(patterns), i => new Mention(i) { Day = _ => days, IsPeriod = days == LastWeek });
        }

        foreach (var (weekday, patterns) in words.Weekdays)
        {
            foreach (var (start, length) in tokens.Find(patterns))
            {
                var isLast = times.IsLast(start - 1, words) || times.IsLast(start + length, words);
                times._mentions.Add(new Mention(start) { Day = today => -DaysSince(weekday, today, isLast) });
            }
        }

        times.Slots(tokens, words);
        foreach (var part in words.Parts.Where(p => p.Day is null))
        {
            times.Add(tokens.Find(part.Words), i => new Mention(i) { Hour = part.Hour });
        }

        for (var i = 0; i < times._mentions.Count; i++)
        {
            times._mentions[i] = times._mentions[i] with { IsStart = IsStart(tokens, words, times._mentions[i].Index) };
        }

        return times;
    }

    /// <summary>"Seit gestern", "desde hace dos días", "seit dem Mittagessen".</summary>
    private static bool IsStart(SentenceTokens tokens, DiaryWords words, int index) =>
        tokens.Is(index, words.Since) || tokens.Is(index - 1, words.Since)
            || (index > 1 && tokens.Is(index - 2, words.Since) && (tokens.Is(index - 1, words.Edge) || tokens.Is(index - 1, words.Ago)));

    /// <summary>"Letzten Freitag", "el viernes pasado".</summary>
    private bool IsLast(int index, DiaryWords words)
    {
        if (index < 0 || index >= _tokens.Count || _tokens.IsTaken(index) || !_tokens.Is(index, words.Last))
        {
            return false;
        }

        _tokens.Take(index, 1);
        return true;
    }

    /// <summary>How long ago a weekday was; "letzten Freitag", said on a Friday, is a week ago.</summary>
    private static int DaysSince(int weekday, DateTime today, bool isLast) => (((int)today.DayOfWeek - weekday + 7) % 7) switch
    {
        0 when isLast => 7,
        var days => days,
    };

    private void Add(IEnumerable<(int Start, int Length)> found, Func<int, Mention> mention) =>
        _mentions.AddRange(found.Select(f => mention(f.Start)));

    /// <summary>"Vor zwei Tagen", "two days ago", "zwei Tage nach der Pizza".</summary>
    private void DaysAgo(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 1; i < tokens.Count; i++)
        {
            var unit = words.DayUnits.FirstOrDefault(u => tokens.Is(i, u.Value)).Key;
            var isBehind = tokens.Is(i + 1, words.AgoBehind);
            var isAgo = tokens.Is(i - 2, words.Ago);
            if (unit == 0 || Number(tokens[i - 1], words) is not { } number || number * unit is not (>= 1 and <= MostDays and var days))
            {
                continue;
            }

            var isLater = tokens.Is(i + 1, words.Later);
            if (isLater || tokens.Is(i + 1, words.After))
            {
                _delay = TimeSpan.FromDays(days);
                tokens.Take(i - 1, isLater ? 3 : 2);
            }
            else if (isAgo || isBehind)
            {
                _mentions.Add(new Mention(i - 1) { Day = _ => -(int)days });
                var start = isAgo ? i - 2 : i - 1;
                tokens.Take(start, i + (isBehind ? 2 : 1) - start);
            }
        }
    }

    /// <summary>"Vor zwei Stunden", "two hours ago", "zwei Stunden später".</summary>
    private void Amounts(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 1; i < tokens.Count; i++)
        {
            var hours = tokens.Is(i, words.Hours);
            if ((!hours && !tokens.Is(i, words.Minutes)) || Number(tokens[i - 1], words) is not { } number || number > (hours ? MostHours : MostHours * 60))
            {
                continue;
            }

            // "Vor einer halben Stunde", "half an hour ago".
            var first = Number(tokens[i - 2], words) is not null ? i - 2 : i - 1;
            var amount = Number(tokens[first], words) is 0.5 ? 0.5 : number;
            var span = hours ? TimeSpan.FromHours(amount) : TimeSpan.FromMinutes(amount);
            var isAgo = tokens.Is(first - 1, words.Ago);
            var isDelay = tokens.Is(first - 1, words.After);
            if (isAgo || tokens.Is(i + 1, words.AgoBehind))
            {
                _mentions.Add(new Mention(first) { Ago = span });
            }
            else if (isDelay || tokens.Is(i + 1, words.Later) || tokens.Is(i + 1, words.After))
            {
                _delay = span;
            }
            else
            {
                _hasDuration = true;
            }

            var start = isAgo || isDelay ? first - 1 : first;
            var end = tokens.Is(i + 1, words.AgoBehind) || tokens.Is(i + 1, words.Later) ? i + 1 : i;
            tokens.Take(start, end - start + 1);
        }

        for (var i = 0; i < tokens.Count; i++)
        {
            // "Después de la cena" is no "después".
            if (tokens.LengthAt(i, words.Later) is > 0 and var length && tokens.LengthAt(i, words.After) <= length)
            {
                Later ??= i;
                tokens.Take(i, length);
            }
        }
    }

    /// <summary>"14:30", "um 3", "halb drei", "15 Uhr", "3 pm".</summary>
    private void Clocks(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens.IsTaken(i))
            {
                continue;
            }

            var half = tokens.Is(i - 1, words.HalfTo);
            var lead = half ? i - 2 : i - 1;
            // "A las" is two words.
            var twoWords = tokens.LengthAt(lead - 1, words.At) == 2 ? 2 : 0;
            var at = tokens.Is(lead, words.At) ? 1 : twoWords;
            var clock = tokens.LengthAt(i + 1, words.Clock);
            var am = tokens.LengthAt(i + 1, words.Am);
            var pm = tokens.LengthAt(i + 1, words.Pm);
            if (Time(tokens[i], words) is not { } time || (clock == 0 && at != 2 && tokens.Is(i, words.Edge)) || (at + clock + am + pm == 0 && !half && !tokens[i].Contains(':', StringComparison.Ordinal)))
            {
                continue;
            }

            time = (half, pm > 0 && time.Hours < 12, am > 0 && time.Hours == 12) switch
            {
                // "Halb eins" is after noon.
                (true, _, _) => time - TimeSpan.FromMinutes(30) + TimeSpan.FromHours(time.Hours == 1 ? 12 : 0),
                (_, true, _) => time + TimeSpan.FromHours(12),
                (_, _, true) => time - TimeSpan.FromHours(12),
                _ => time,
            };
            var start = lead + 1 - at;
            _mentions.Add(new Mention(start) { Clock = time, IsExact = am + pm > 0 || tokens[i].Contains(':', StringComparison.Ordinal) });
            tokens.Take(start, i + 1 + Math.Max(clock, Math.Max(am, pm)) - start);
        }
    }

    private void Slots(SentenceTokens tokens, DiaryWords words)
    {
        foreach (var (slot, patterns) in words.Meals)
        {
            foreach (var (start, _) in tokens.Find(patterns))
            {
                var relation = RelationOf(tokens, words, start);
                Meal ??= slot;
                EatenMeal ??= relation == Relation.During ? start : null;
                _mentions.Add(new Mention(start) { Slot = slot, IsMeal = true, Relation = relation });
            }
        }

        for (var i = 0; i < tokens.Count; i++)
        {
            if (!tokens.IsTaken(i) && tokens.Is(i, words.Food) && RelationOf(tokens, words, i) is not Relation.During and var relation)
            {
                tokens.Take(i, 1);
                _mentions.Add(new Mention(i) { IsMeal = true, Relation = relation });
            }
        }
    }

    private static Relation RelationOf(SentenceTokens tokens, DiaryWords words, int index)
    {
        for (var i = index - 1; i >= Math.Max(0, index - 3); i--)
        {
            if (tokens.Is(i, words.After))
            {
                return Relation.After;
            }

            if (tokens.Is(i, words.Before))
            {
                return Relation.Before;
            }
        }

        return Relation.During;
    }

    private static double? Number(string word, DiaryWords words)
    {
        var digits = word.Length == 0 ? null
            : words.Numbers.FirstOrDefault(n => n.Value.Any(w => DiaryWords.Fold(w) == word)).Key ?? word;
        return double.TryParse(digits?.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static TimeSpan? Time(string word, DiaryWords words)
    {
        var parts = word.Split(':', '.');
        if (word.Contains(',', StringComparison.Ordinal) || (parts.Length == 2 && parts[1].Length != 2))
        {
            // "2,5" is an amount.
            return null;
        }

        var minutes = parts.Length == 2 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        return Number(parts[0], words) is { } hours and < 24 && hours % 1 == 0 && minutes < 60 ? new TimeSpan((int)hours, minutes, 0) : null;
    }
}
