namespace DAOlicious.Data;

/// <summary>The times a diary sentence names, and what they mean for the complaint and the meal.</summary>
internal sealed partial class SentenceTimes
{
    private static readonly TimeSpan UsualDelay = TimeSpan.FromHours(1);

    private readonly List<Mention> _mentions = [];
    private readonly SentenceTokens _tokens;

    /// <summary>Hours between eating and the complaint ("zwei Stunden später").</summary>
    private TimeSpan? _delay;

    /// <summary>It names how long something was ("eine Stunde alles gut").</summary>
    private bool _hasDuration;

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

    /// <summary>
    /// Whether what is said to be good holds for one whole day: "gestern", but not "am Morgen", "um 8",
    /// "nach dem Abendessen", "seit zwei Stunden" or two days. "Seit gestern" covers today.
    /// </summary>
    /// <param name="now">Local time.</param>
    /// <param name="isOfMeal">Whether the time at a word only says when something was eaten.</param>
    public bool IsWholeDay(DateTime now, Func<int, bool> isOfMeal)
    {
        var left = _mentions.FindAll(m => m.Relation != Relation.During || !isOfMeal(m.Index));
        return !_hasDuration && _delay is null && Later is null
            && left.TrueForAll(m => m.IsStart ? m.Day?.Invoke(now) < 0 : m is { Day: not null, Hour: null, IsPeriod: false })
            && left.Select(m => m.IsStart ? 0 : m.Day!(now)).Distinct().Count() <= 1;
    }

    /// <summary>"Seit gestern alles gut" is about today, not about the day it started.</summary>
    public void ForgetStart()
    {
        if (_mentions.Exists(m => m.IsStart))
        {
            _ = _mentions.RemoveAll(m => !m.IsMeal);
        }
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
    /// <param name="wellAt">Where the sentence says that something went well, beside a complaint.</param>
    public (DateTime Complaint, DateTime Meal, bool KnowsMeal) Resolve(DateTime now, int? complaint, int? food, Func<DateOnly, MealSlot?, DateTime?> eatenAt, IReadOnlyList<int> wellAt)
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
        return (complaintAt, Past(mealAt, now), ofFood.Exists(m => m.IsMeal || m.Hour is not null || IsPoint(m)));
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

        /// <summary>More than a day ("letzte Woche").</summary>
        public bool IsPeriod { get; init; }

        /// <summary>When something began ("seit gestern").</summary>
        public bool IsStart { get; init; }
    }
}
