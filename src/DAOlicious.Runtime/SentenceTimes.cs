using System.Globalization;

namespace DAOlicious.Data;

/// <summary>The times a diary sentence names, and what they mean for the complaint and the meal.</summary>
internal sealed class SentenceTimes
{
    private static readonly TimeSpan UsualDelay = TimeSpan.FromHours(1);

    private readonly List<Mention> _mentions = [];

    /// <summary>Hours between eating and the complaint ("zwei Stunden später").</summary>
    private TimeSpan? _delay;

    private SentenceTimes()
    {
    }

    private enum Relation
    {
        During = 0,
        After = 1,
        Before = 2,
    }

    /// <summary>The meal the sentence names.</summary>
    public MealSlot? Meal { get; private set; }

    /// <summary>Where a meal is named as eaten ("zum Frühstück"), not only as a time ("nach dem Frühstück").</summary>
    public int? EatenMeal { get; private set; }

    /// <summary>Where "danach" or "später" stands: what comes before it was eaten first.</summary>
    public int? Later { get; private set; }

    /// <summary>Finds every time in the sentence and takes its words.</summary>
    public static SentenceTimes Read(SentenceTokens tokens, DiaryWords words)
    {
        var times = new SentenceTimes();
        times.Amounts(tokens, words);
        times.Clocks(tokens, words);
        times.Add(tokens.Find(words.Now), i => new Mention(i) { Ago = TimeSpan.Zero });
        foreach (var part in words.Parts.Where(p => p.Day is not null))
        {
            times.Add(tokens.Find(part.Words), i => new Mention(i) { Hour = part.Hour, Day = _ => part.Day!.Value });
        }

        foreach (var (days, patterns) in words.Days)
        {
            times.Add(tokens.Find(patterns), i => new Mention(i) { Day = _ => days });
        }

        foreach (var (weekday, patterns) in words.Weekdays)
        {
            times.Add(tokens.Find(patterns), i => new Mention(i) { Day = today => -(((int)today.DayOfWeek - weekday + 7) % 7) });
        }

        times.Slots(tokens, words);
        foreach (var part in words.Parts.Where(p => p.Day is null))
        {
            times.Add(tokens.Find(part.Words), i => new Mention(i) { Hour = part.Hour });
        }

        return times;
    }

    /// <summary>
    /// The local times of the complaint and the meal. Each named time belongs to what comes next in
    /// the sentence, or to what came before when nothing follows; what has no time of its own goes
    /// by the other. Nothing lies in the future.
    /// </summary>
    /// <param name="now">Local time.</param>
    /// <param name="complaint">Where the complaint stands; null when there is none.</param>
    /// <param name="food">Where the food stands; null when there is none.</param>
    /// <param name="eatenAt">When a meal was logged.</param>
    public (DateTime Complaint, DateTime Meal) Resolve(DateTime now, int? complaint, int? food, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        var ofFood = _mentions.Where(m => food is { } f && (complaint is not { } c || BelongsTo(m, f, c))).ToList();
        var ofComplaint = _mentions.Except(ofFood).ToList();
        var complaintDay = Day(ofComplaint, now);
        var mealDay = Day(ofFood, now);

        var meal = At(ofFood, mealDay ?? complaintDay, now, eatenAt);
        var felt = At(ofComplaint, complaintDay ?? mealDay, now, eatenAt);
        var sameDay = food is not null && (complaintDay is null || mealDay is null || complaintDay == mealDay);
        meal ??= sameDay && felt is { } f1 ? f1 - (_delay ?? UsualDelay) : Noon(mealDay, now);
        felt ??= sameDay && meal is { } m1 ? m1 + (_delay ?? UsualDelay) : Noon(complaintDay, now);
        // "Zum Zmittag Pizza, Bauchweh": both times unknown means now, eaten a little earlier.
        var mealAt = meal ?? (complaint is null ? now : now - (_delay ?? UsualDelay));
        return (Past(felt ?? now, now), Past(mealAt, now));
    }

    private static DateTime Past(DateTime at, DateTime now) => at > now ? now : at;

    private static bool BelongsTo(Mention mention, int own, int other) =>
        (mention.IsMeal && mention.Relation == Relation.During)
        || (mention.Relation != Relation.After && (mention.Index < own, mention.Index < other) switch
        {
            (true, true) => own < other,
            (true, false) => true,
            (false, true) => false,
            _ => own > other,
        });

    private static int? Day(List<Mention> mentions, DateTime now) => mentions.Find(m => m.Day is not null)?.Day!(now);

    private DateTime? At(List<Mention> mentions, int? day, DateTime now, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        if (mentions.Find(m => m.Ago is not null)?.Ago is { } ago)
        {
            return now - ago;
        }

        var date = now.Date.AddDays(day ?? 0);
        var part = mentions.Find(m => m.Hour is not null)?.Hour;
        if (mentions.Find(m => m.Clock is not null) is { } clock)
        {
            return OnClock(clock, date, day, part, now);
        }

        var meal = mentions.Find(m => m.IsMeal);
        DateTime? inPart = part is { } hour ? LastTime(date.AddHours(hour), day, now) : null;
        return meal is null ? inPart : AroundMeal(meal, date, day, now, eatenAt);
    }

    /// <summary>An earlier day without a time of day.</summary>
    private static DateTime? Noon(int? day, DateTime now) => day is null or 0 ? null : now.Date.AddDays(day.Value).AddHours(12);

    private static DateTime OnClock(Mention clock, DateTime date, int? day, int? part, DateTime now)
    {
        var early = date + clock.Clock!.Value;
        if (clock.IsExact || clock.Clock.Value.Hours is 0 or >= 12)
        {
            return LastTime(early, day, now, TimeSpan.Zero);
        }

        var late = early.AddHours(12);
        var probablyLate = date == now.Date ? late <= now : clock.Clock.Value.Hours < 7;
        var isLate = part is { } hour ? hour >= 12 : probablyLate;
        return isLate ? late : LastTime(early, day, now, TimeSpan.Zero);
    }

    private DateTime? AroundMeal(Mention meal, DateTime date, int? day, DateTime now, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        var usual = meal.Slot is { } slot ? LastTime(date + UsualTime(slot), day, now) : (DateTime?)null;
        var eaten = eatenAt(DateOnly.FromDateTime(usual ?? date), meal.Slot) ?? usual;
        return meal.Relation switch
        {
            Relation.After => eaten + (_delay ?? UsualDelay),
            Relation.Before => eaten - UsualDelay,
            Relation.During or _ => eaten,
        };
    }

    /// <summary>A usual time that is still far off today was meant for yesterday ("nach dem Abendessen" in the morning).</summary>
    private static DateTime LastTime(DateTime at, int? day, DateTime now, TimeSpan? tolerance = null) =>
        day is null && at > now + (tolerance ?? TimeSpan.FromHours(2)) ? at.AddDays(-1) : at;

    /// <summary>When a meal usually is.</summary>
    internal static TimeSpan UsualTime(MealSlot slot) => slot switch
    {
        MealSlot.Breakfast => new TimeSpan(8, 0, 0),
        MealSlot.Lunch => new TimeSpan(12, 30, 0),
        MealSlot.Dinner or _ => new TimeSpan(19, 0, 0),
    };

    private void Add(IEnumerable<(int Start, int Length)> found, Func<int, Mention> mention) =>
        _mentions.AddRange(found.Select(f => mention(f.Start)));

    /// <summary>"Vor zwei Stunden", "two hours ago", "zwei Stunden später".</summary>
    private void Amounts(SentenceTokens tokens, DiaryWords words)
    {
        for (var i = 1; i < tokens.Count; i++)
        {
            var hours = tokens.Is(i, words.Hours);
            if ((!hours && !tokens.Is(i, words.Minutes)) || Number(tokens[i - 1], words) is not { } number)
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

            var start = isAgo || isDelay ? first - 1 : first;
            var end = tokens.Is(i + 1, words.AgoBehind) || tokens.Is(i + 1, words.Later) ? i + 1 : i;
            tokens.Take(start, end - start + 1);
        }

        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens.LengthAt(i, words.Later) is > 0 and var length)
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
            if (Time(tokens[i], words) is not { } time || (at + clock + am + pm == 0 && !half && !tokens[i].Contains(':', StringComparison.Ordinal)))
            {
                continue;
            }

            time = (half, pm > 0 && time.Hours < 12, am > 0 && time.Hours == 12) switch
            {
                (true, _, _) => time - TimeSpan.FromMinutes(30),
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
        return double.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static TimeSpan? Time(string word, DiaryWords words)
    {
        var parts = word.Split(':', '.');
        var minutes = parts.Length == 2 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        return Number(parts[0], words) is { } hours and < 24 && hours % 1 == 0 && minutes < 60 ? new TimeSpan((int)hours, minutes, 0) : null;
    }

    private sealed record Mention(int Index)
    {
        /// <summary>Days from today, given today.</summary>
        public Func<DateTime, int>? Day { get; init; }

        public TimeSpan? Ago { get; init; }

        public TimeSpan? Clock { get; init; }

        /// <summary>Not to be read as the afternoon.</summary>
        public bool IsExact { get; init; }

        public int? Hour { get; init; }

        public bool IsMeal { get; init; }

        public MealSlot? Slot { get; init; }

        public Relation Relation { get; init; }
    }
}
