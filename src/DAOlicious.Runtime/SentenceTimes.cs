using System.Globalization;

namespace DAOlicious.Data;

/// <summary>The times a diary sentence names, and what they mean for the complaint and the meal.</summary>
internal sealed class SentenceTimes
{
    private static readonly TimeSpan UsualDelay = TimeSpan.FromHours(1);

    /// <summary>The diary keeps longer than that, but nobody counts further back in days.</summary>
    private const double MostDays = 31;

    /// <summary>Longer ago is no diary entry of today or yesterday any more.</summary>
    private const double MostHours = 72;

    private readonly List<Mention> _mentions = [];
    private readonly SentenceTokens _tokens;

    /// <summary>Hours between eating and the complaint ("zwei Stunden später").</summary>
    private TimeSpan? _delay;

    private SentenceTimes(SentenceTokens tokens)
    {
        _tokens = tokens;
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

    /// <summary>It only speaks of a part of the day ("vor dem Essen", "seit zwei Stunden"); "seit gestern" covers today.</summary>
    /// <param name="now">Local time.</param>
    public bool IsPartOfADay(DateTime now) =>
        _mentions.Exists(m => m is { IsMeal: true, Relation: Relation.Before } || (m.IsStart && !(m.Day?.Invoke(now) < 0)));

    /// <summary>"Seit gestern alles gut" is about today, not about the day it started.</summary>
    public void ForgetStart()
    {
        if (_mentions.Exists(m => m.IsStart))
        {
            _ = _mentions.RemoveAll(m => !m.IsMeal);
        }
    }

    /// <summary>Finds every time in the sentence and takes its words.</summary>
    public static SentenceTimes Read(SentenceTokens tokens, DiaryWords words)
    {
        var times = new SentenceTimes(tokens);
        times.DaysAgo(tokens, words);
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

    /// <summary>
    /// The local times of the complaint and the meal. Each named time belongs to what comes next in
    /// the sentence, or to what came before when nothing follows; what has no time of its own goes
    /// by the other. Nothing lies in the future.
    /// </summary>
    /// <param name="now">Local time.</param>
    /// <param name="complaint">Where the complaint stands; null when there is none.</param>
    /// <param name="food">Where the food stands; null when there is none.</param>
    /// <param name="eatenAt">When a meal was logged.</param>
    /// <param name="wellAt">Where the sentence says that something went well, beside a complaint.</param>
    public (DateTime Complaint, DateTime Meal) Resolve(DateTime now, int? complaint, int? food, Func<DateOnly, MealSlot?, DateTime?> eatenAt, IReadOnlyList<int> wellAt)
    {
        DropOtherDays(complaint, food, wellAt);
        var (ofFood, ofComplaint) = Split(complaint, food);
        var complaintDay = Day(food is null && complaint is { } c ? [.. ofComplaint.OrderBy(m => _tokens.InOneClause(m.Index, c) ? 0 : 1).ThenBy(m => Math.Abs(m.Index - c)).ThenBy(m => m.Index)] : ofComplaint, now);
        var mealDay = Day(ofFood, now);

        var meal = At(ofFood, mealDay ?? complaintDay, now, eatenAt);
        var felt = At(ofComplaint, complaintDay ?? mealDay, now, eatenAt);
        var sameDay = food is not null && (complaintDay is null || mealDay is null || complaintDay == mealDay);
        meal ??= sameDay && felt is { } f1 ? f1 - (_delay ?? UsualDelay) : Noon(mealDay, now);
        felt ??= sameDay && meal is { } m1 ? m1 + (_delay ?? UsualDelay) : Noon(complaintDay, now);
        // "Zum Zmittag Pizza, Bauchweh": both times unknown means now, eaten a little earlier.
        var complaintAt = Past(felt ?? now, now);
        var mealAt = meal ?? NamedMeal(complaintDay, complaintAt, now, eatenAt) ?? (complaint is null ? now : complaintAt - (_delay ?? UsualDelay));
        return (complaintAt, Past(mealAt, now));
    }

    /// <summary>"Bauchweh nach dem Abendessen": the meal has a time although no food is named.</summary>
    private DateTime? NamedMeal(int? day, DateTime complaintAt, DateTime now, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        if (_mentions.Find(m => m is { IsMeal: true, Slot: not null }) is not { } meal)
        {
            return null;
        }

        var at = AroundMeal(meal with { Relation = Relation.During }, now.Date.AddDays(day ?? 0), day, now, eatenAt);
        // Felt this morning, after the dinner of last night.
        return meal.Relation == Relation.After && at > complaintAt ? at.Value.AddDays(at.Value.Date == complaintAt.Date && complaintAt.TimeOfDay < UsualTime(meal.Slot!.Value) ? -1 : 0) : at;
    }

    /// <summary>
    /// "Gestern Bauchweh, heute alles gut": the day of a clause that is about something else says nothing
    /// about the complaint, unless it is the only one ("gestern kein Kopfweh, aber Bauchweh").
    /// </summary>
    private void DropOtherDays(int? complaint, int? food, IReadOnlyList<int> wellAt)
    {
        if (complaint is not { } c)
        {
            return;
        }

        var days = _mentions.FindAll(m => m.Day is not null);
        var hasOwn = days.Exists(d => _tokens.InOneClause(d.Index, c));
        var others = days.FindAll(d => !_tokens.InOneClause(d.Index, c)
            && !(food is { } f && _tokens.InOneClause(d.Index, f))
            && !_mentions.Exists(m => m.IsMeal && _tokens.InOneClause(d.Index, m.Index))
            && (hasOwn || (wellAt.Any(w => _tokens.InOneClause(d.Index, w)) && (d.Index > c || days.Exists(o => !_tokens.InOneClause(o.Index, d.Index))))));
        _ = _mentions.RemoveAll(m => others.Exists(d => _tokens.InOneClause(d.Index, m.Index)));
    }

    /// <summary>Which times go with the food and which with the complaint.</summary>
    private (List<Mention> Food, List<Mention> Complaint) Split(int? complaint, int? food)
    {
        if (food is not { } f || complaint is not { } c)
        {
            return food is null ? ([], [.. _mentions.Where(m => !IsPoint(m) || m == Nearest(complaint ?? 0))]) : ([.. _mentions], []);
        }

        var ofFood = _mentions.Where(m => BelongsTo(m, f, c)).OrderBy(m => m.Index).ToList();
        var ofComplaint = _mentions.Except(ofFood).OrderBy(m => m.Index).ToList();
        // "Pizza um 12 um 15 Uhr Bauchweh": two times in a row are one for each.
        if (f < c)
        {
            GiveFirst(ofComplaint, ofFood);
        }
        else
        {
            GiveFirst(ofFood, ofComplaint);
        }

        return (ofFood, ofComplaint);
    }

    /// <summary>"Sitzung um 12, um 15 Uhr Bauchweh": the time beside the complaint is its own.</summary>
    private Mention? Nearest(int complaint) =>
        _mentions.Where(IsPoint).OrderBy(m => _tokens.InOneClause(m.Index, complaint) ? 0 : 1).ThenBy(m => Math.Abs(m.Index - complaint)).FirstOrDefault();

    private static void GiveFirst(List<Mention> from, List<Mention> to)
    {
        if (to.Count == 0 && from.Count(IsPoint) > 1)
        {
            var second = from.FindIndex(from.FindIndex(IsPoint) + 1, IsPoint);
            to.AddRange(from.Take(second));
            from.RemoveRange(0, second);
        }
    }

    private static bool IsPoint(Mention mention) => mention.Clock is not null || mention.Ago is not null;

    private static DateTime Past(DateTime at, DateTime now) => at > now ? now : at;

    private bool BelongsTo(Mention mention, int food, int complaint)
    {
        if (mention.IsMeal && mention.Relation != Relation.Before)
        {
            return mention.Relation == Relation.During;
        }

        var (besideFood, besideComplaint) = (_tokens.InOneClause(mention.Index, food), _tokens.InOneClause(mention.Index, complaint));
        return besideFood != besideComplaint
            ? besideFood
            : (mention.Index < food, mention.Index < complaint) switch
            {
                (true, true) => food < complaint,
                (true, false) => true,
                (false, true) => false,
                _ => food > complaint,
            };
    }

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

    private static int? Day(List<Mention> mentions, DateTime now) => mentions.Find(m => m.Day is not null)?.Day!(now);

    private DateTime? At(List<Mention> mentions, int? day, DateTime now, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        if (mentions.Find(m => m.Ago is not null)?.Ago is { } ago)
        {
            return now - ago;
        }

        var date = now.Date.AddDays(day ?? 0);
        var part = mentions.Find(m => m.Hour is not null)?.Hour;
        var meal = mentions.Find(m => m.IsMeal);
        if (mentions.Find(m => m.Clock is not null) is { } clock)
        {
            return OnClock(clock, date, day, part ?? (meal?.Slot is { } slot ? (int)UsualTime(slot).TotalHours : null), now);
        }

        DateTime? inPart = part is { } hour ? LastTime(date.AddHours(hour), day, now) : null;
        // "Heute Morgen Kopfweh nach dem Abendessen": felt in the morning.
        return meal is null || (inPart is not null && meal is { Relation: Relation.After, Slot: not null })
            ? inPart
            : AroundMeal(meal, date, day, now, eatenAt) ?? inPart;
    }

    /// <summary>An earlier day without a time of day.</summary>
    private static DateTime? Noon(int? day, DateTime now) => day is null or 0 ? null : now.Date.AddDays(day.Value).AddHours(12);

    private static DateTime OnClock(Mention clock, DateTime date, int? day, int? part, DateTime now)
    {
        var early = date + clock.Clock!.Value;
        var hour = clock.Clock.Value.Hours;
        if (!clock.IsExact && hour == 12 && part is < 6)
        {
            // "Um 12 in der Nacht".
            return LastTime(early.AddHours(-12), day, now, TimeSpan.Zero);
        }

        if (clock.IsExact || hour is 0 or >= 12)
        {
            return LastTime(early, day, now, TimeSpan.Zero);
        }

        var late = early.AddHours(12);
        var probablyLate = date == now.Date ? late <= now : hour < 7;
        // The nearer one to the time of day or meal: "zum Frühstück um 7", "zum Abendessen um 7", "um 1 am Mittag".
        var isLate = part is { } named ? Math.Abs(hour + 12 - named) < Math.Abs(hour - named) : probablyLate;
        return LastTime(isLate ? late : early, day, now, TimeSpan.Zero);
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

        /// <summary>When something began ("seit gestern").</summary>
        public bool IsStart { get; init; }
    }
}
