namespace DAOlicious.Data;

/// <summary>Words of a meal with guests (<c>data/evening-words.json</c>); the file explains each list.</summary>
public sealed record EveningWords
{
    /// <summary>People of unknown number ("Freunde"), counted by the number before them.</summary>
    public required IReadOnlyList<string> Guests { get; init; }

    /// <summary>One person each ("Freundin", "Bruder").</summary>
    public required IReadOnlyList<string> One { get; init; }

    /// <summary>Groups of a fixed size ("Eltern"), keyed by the size.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Groups { get; init; }

    /// <summary>Two words before an hour that move it, keyed by the minutes ("half past" 30, "viertel vor" -15).</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<string>> MinutesBefore { get; init; } = new Dictionary<int, IReadOnlyList<string>>();

    /// <summary>Words behind an hour that move it, keyed by the minutes ("y media" 30, "menos cuarto" -15).</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<string>> MinutesAfter { get; init; } = new Dictionary<int, IReadOnlyList<string>>();

    /// <summary>Number words beside those of the diary: hours as people say them ("achti"), numbers above twelve.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Numbers { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Words for "half to" beside those of the diary ("haubi").</summary>
    public IReadOnlyList<string> HalfTo { get; init; } = [];

    /// <summary>Words between two numbers that leave the number open ("de cuatro a seis").</summary>
    public IReadOnlyList<string> Between { get; init; } = [];

    /// <summary>Negations of the diary that say nothing against an evening: a wish ("ohne Fisch").</summary>
    public IReadOnlyList<string> Without { get; init; } = [];

    /// <summary>People counted only by their number ("sechs Leute"); no proof of guests alone.</summary>
    public required IReadOnlyList<string> Heads { get; init; }

    /// <summary>Guests without a number ("Besuch").</summary>
    public required IReadOnlyList<string> Visit { get; init; }

    /// <summary>Words that say somebody comes to the household ("kommen", "eingeladen").</summary>
    public required IReadOnlyList<string> Come { get; init; }

    /// <summary>Occasions ("Geburtstag").</summary>
    public required IReadOnlyList<string> Occasions { get; init; }

    /// <summary>The whole table, household included ("zu sechst"), keyed by the number.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Table { get; init; }

    /// <summary>Words that leave a number open ("ein paar", "etwa").</summary>
    public required IReadOnlyList<string> Vague { get; init; }

    /// <summary>Words of a sentence about something else: a recipe search, eating at somebody else's.</summary>
    public required IReadOnlyList<string> Not { get; init; }

    /// <summary>Words of a meal that is over ("hatten", "waren").</summary>
    public required IReadOnlyList<string> Past { get; init; }

    /// <summary>The words of a base language; German when there are none.</summary>
    public static EveningWords For(string? language) => SentenceWords<EveningWords>.For("evening-words.json", language);
}

/// <summary>What a sentence says about a meal with guests (docs/plans/evening.md).</summary>
/// <param name="Day">Day of the meal.</param>
/// <param name="DaySaid">Whether the sentence named the day; else it is the next time the meal comes.</param>
/// <param name="Meal">The meal.</param>
/// <param name="ServeAt">When it is served; the meal's usual time when the sentence names none.</param>
/// <param name="Guests">Guests still to ask, or null when the sentence gives no number.</param>
/// <param name="Table">The whole table with the household ("zu sechst"), or null.</param>
/// <param name="Known">Ids of people the household keeps who were named; they are not asked again.</param>
/// <param name="Occasion">The occasion as written ("Geburtstag"), or null for a plain visit.</param>
public sealed record EveningReading(
    DateOnly Day,
    bool DaySaid,
    MealSlot Meal,
    TimeOnly ServeAt,
    int? Guests,
    int? Table,
    IReadOnlyList<string> Known,
    string? Occasion);

/// <summary>
/// Reads "Samstag kommen vier Freunde zum Znacht" (docs/plans/evening.md): day, meal, serving time
/// and guests of a meal the household hosts. Fixed words, no model: the same sentence gives the
/// same reading, and reading changes nothing. It answers only on proof, so that a recipe search
/// or a diary sentence is left to its own reader.
/// </summary>
public static class EveningSentence
{
    /// <summary>Longer texts are no sentence about one meal.</summary>
    public const int MaxLength = 200;

    /// <summary>More guests than any table of the app seats are a misread number.</summary>
    private const int MostGuests = 40;

    private static readonly TimeOnly Dinner = new(18, 30);
    private static readonly TimeOnly Lunch = new(12, 30);
    private static readonly TimeOnly Breakfast = new(10, 0);

    /// <summary>The usual serving time of a meal.</summary>
    public static TimeOnly UsualTime(MealSlot meal) => (meal == MealSlot.Breakfast, meal == MealSlot.Lunch) switch
    {
        (true, _) => Breakfast,
        (_, true) => Lunch,
        _ => Dinner,
    };

    /// <summary>Reads a sentence; null unless it clearly plans a meal with guests.</summary>
    /// <param name="text">The sentence as typed.</param>
    /// <param name="language">Base language of the app (<c>de</c>, <c>en</c>, <c>es</c>).</param>
    /// <param name="now">The household's local time.</param>
    /// <param name="people">People the household keeps besides its own (id and name).</param>
    public static EveningReading? Read(string? text, string? language, DateTime now, IReadOnlyList<(string Id, string Name)> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength)
        {
            return null;
        }

        var tokens = new SentenceTokens(text);
        var words = EveningWords.For(language);
        var diary = WithOwnNumbers(DiaryWords.For(language), words);
        var ahead = AheadWords.For(language);
        var all = Enumerable.Range(0, tokens.Count).ToList();
        // "Es kommen keine Gäste" plans nothing; a negation is never worth a guess.
        var no = diary.No.Except(words.Without, StringComparer.Ordinal).ToList();
        if (tokens.Count < 2 || tokens.IsQuestion || SentenceDates.LooksBack(tokens, ahead)
            || all.Exists(i => tokens.Is(i, words.Not) || tokens.Is(i, words.Past) || tokens.Is(i, no)))
        {
            return null;
        }

        var today = DateOnly.FromDateTime(now);
        var day = SentenceDates.Read(tokens, diary, ahead, today);
        if (day is { IsNoDay: true })
        {
            return null;
        }

        var clock = Clock(tokens, words, diary);
        var known = people.Where(p => all.Exists(i => !tokens.IsTaken(i) && tokens.Is(i, [p.Name]))).Select(p => p.Id).ToList();
        var occasion = all.Where(i => tokens.Is(i, words.Occasions)).Select(i => (int?)i).FirstOrDefault();
        var comes = all.Exists(i => tokens.Is(i, words.Come));
        var (guests, proven) = Count(tokens, words, diary, comes || occasion is not null || known.Count > 0);
        var isHosting = (proven || known.Count > 0) && (day is not null || comes);
        if (!isHosting && !(occasion is not null && day is not null))
        {
            return null;
        }

        var slot = all.Select(i => diary.Meals.FirstOrDefault(m => tokens.Is(i, m.Value))).Where(m => m.Value is not null).Select(m => (MealSlot?)m.Key).FirstOrDefault()
            ?? SlotOf(day?.Hour ?? PartHour(tokens, diary));
        var serveAt = clock is { } said ? Later(said, slot) : (TimeOnly?)null;
        var meal = slot ?? (serveAt is { } at ? SlotAt(at.Hour) : MealSlot.Dinner);
        var time = serveAt ?? UsualTime(meal);
        var date = day?.Day ?? today;
        // The meal of today that is over is the next one: a week later for a weekday, else tomorrow.
        if (date == today && now.TimeOfDay > time.ToTimeSpan() && day is not { IsWeekday: false })
        {
            date = today.AddDays(day is null ? 1 : 7);
        }

        var table = words.Table.Where(t => all.Exists(i => tokens.Is(i, t.Value))).Select(t => (int?)t.Key).FirstOrDefault();
        return new(date, day is not null, meal, time, guests, table, known, occasion is { } o ? tokens.Written(o, o) : null);
    }

    private static DiaryWords WithOwnNumbers(DiaryWords diary, EveningWords words) => diary with
    {
        HalfTo = [.. diary.HalfTo, .. words.HalfTo],
        Numbers = diary.Numbers.Keys.Union(words.Numbers.Keys, StringComparer.Ordinal).ToDictionary(
            k => k,
            k => (IReadOnlyList<string>)[.. diary.Numbers.GetValueOrDefault(k) ?? [], .. words.Numbers.GetValueOrDefault(k) ?? []],
            StringComparer.Ordinal),
    };

    /// <summary>
    /// The guests the sentence counts. Null when any of them has no number ("Freunde", "ein paar
    /// Freunde"): a guess would plan the wrong amounts.
    /// </summary>
    private static (int? Guests, bool Proven) Count(SentenceTokens tokens, EveningWords words, DiaryWords diary, bool isHosting)
    {
        var sum = 0;
        var isOpen = false;
        var isProven = false;
        for (var i = 0; i < tokens.Count; i++)
        {
            var group = words.Groups.FirstOrDefault(g => tokens.Is(i, g.Value));
            var isGuests = tokens.Is(i, words.Guests);
            var isOne = tokens.Is(i, words.One);
            var isHeads = isHosting && tokens.Is(i, words.Heads);
            if (tokens.Is(i, words.Visit))
            {
                // "Besuch von zwei Kollegen": the visit itself has no number, the people behind it may.
                isProven = true;
                continue;
            }

            if (group.Value is null && !isGuests && !isOne && !isHeads)
            {
                continue;
            }

            var number = NumberBefore(tokens, words, diary, i);
            isProven |= !isHeads || number > 0;
            if (group.Value is not null)
            {
                sum += group.Key;
            }
            else if (number is > 0 and <= MostGuests)
            {
                sum += number.Value;
            }
            else if (isOne && number is null)
            {
                sum++;
            }
            else
            {
                isOpen = true;
            }
        }

        return (isOpen || sum == 0 ? null : sum, isProven);
    }

    /// <summary>
    /// The number in front of a word, over at most two describing words ("vier gute Freunde");
    /// 0 when a vague word stands there ("ein paar Freunde"), null when there is none.
    /// </summary>
    private static int? NumberBefore(SentenceTokens tokens, EveningWords words, DiaryWords diary, int index)
    {
        for (var i = index - 1; i >= Math.Max(0, index - 3) && !tokens.BreaksBefore(i + 1); i--)
        {
            if (tokens.Is(i, words.Vague))
            {
                return 0;
            }

            if (!tokens.IsTaken(i) && SentenceDates.Number(tokens, diary, i) is { } number)
            {
                var isRange = i > 1 && tokens.Is(i - 1, words.Between) && SentenceDates.Number(tokens, diary, i - 2) is not null;
                return (i > 0 && tokens.Is(i - 1, words.Vague)) || isRange ? 0 : number;
            }
        }

        return null;
    }

    /// <summary>"Um 19 Uhr", "19:30", "um halb acht", "viertel vor acht", "at half past seven", "a las ocho y media"; takes its words.</summary>
    private static TimeSpan? Clock(SentenceTokens tokens, EveningWords words, DiaryWords diary)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens.IsTaken(i))
            {
                continue;
            }

            var half = tokens.Is(i - 1, diary.HalfTo);
            var before = words.MinutesBefore.FirstOrDefault(m => tokens.LengthAt(i - 2, m.Value) == 2);
            var past = before.Value is not null;
            var lead = i - 1 - (half ? 1 : 0) - (past ? 2 : 0);
            var at = tokens.LengthAt(lead - 1, diary.At) == 2 ? 2 : 0;
            if (at == 0 && tokens.LengthAt(lead, diary.At.Except(diary.DateLead)) == 1)
            {
                at = 1;
            }

            var unit = Math.Max(tokens.LengthAt(i + 1, diary.Clock), Math.Max(tokens.LengthAt(i + 1, diary.Am), tokens.LengthAt(i + 1, diary.Pm)));
            var parts = tokens[i].Split(':', '.');
            var isWritten = parts.Length == 2 && tokens[i].Contains(':', StringComparison.Ordinal);
            if ((at == 0 && unit == 0 && !half && !past && !isWritten) || parts.Length > 2
                || (parts.Length == 1 ? SentenceDates.Number(tokens, diary, i) : SentenceDates.Whole(parts[0])) is not (>= 0 and <= 24 and var hour)
                || (parts.Length == 2 ? SentenceDates.Whole(parts[1]) : 0) is not (>= 0 and < 60 and var minute))
            {
                continue;
            }

            if (tokens.LengthAt(i + 1, diary.Pm) > 0 && hour < 12)
            {
                hour += 12;
            }

            // "19 Uhr 30".
            var behind = i + 1 + unit;
            if (parts.Length == 1 && unit > 0 && tokens.Is(i + 1, diary.Clock) && SentenceDates.Whole(tokens[behind]) is >= 0 and < 60 and var more && !tokens.IsTaken(behind))
            {
                minute = more;
                unit++;
            }

            var (afterMinutes, afterLength) = words.MinutesAfter.Select(m => (Minutes: m.Key, Length: tokens.LengthAt(i + 1 + unit, m.Value))).FirstOrDefault(m => m.Length > 0);
            var shift = 0;
            if (parts.Length == 1 && minute == 0 && (past || afterLength > 0))
            {
                shift = past ? before.Key : afterMinutes;
                unit += afterLength;
            }

            var start = lead + 1 - at;
            tokens.Take(Math.Max(0, start), i + 1 + unit - Math.Max(0, start));
            var time = new TimeSpan(hour % 24, minute, 0) + TimeSpan.FromMinutes(shift - (half ? 30 : 0));
            return time < TimeSpan.Zero ? time + TimeSpan.FromHours(24) : time;
        }

        return null;
    }

    /// <summary>
    /// A time said without "p.m." is the later one where nobody hosts at the earlier: "um 7" is
    /// 19:00, "um 3" is 15:00. From ten to noon it stays, and a morning meal keeps its hour.
    /// </summary>
    private static TimeOnly Later(TimeSpan said, MealSlot? slot)
    {
        var isMorning = slot == MealSlot.Breakfast && said.Hours >= 7;
        var hours = said.Hours is >= 1 and <= 9 && !isMorning ? said.Hours + 12 : said.Hours;
        return new(hours, said.Minutes);
    }

    /// <summary>The hour of a day part in the sentence ("abend"), or null.</summary>
    private static int? PartHour(SentenceTokens tokens, DiaryWords diary) =>
        Enumerable.Range(0, tokens.Count)
            .Where(i => !tokens.IsTaken(i))
            .Select(i => diary.Parts.FirstOrDefault(p => p.Day is null && tokens.Is(i, p.Words))?.Hour)
            .FirstOrDefault(h => h is not null);

    private static MealSlot? SlotOf(int? hour) => hour is { } h ? SlotAt(h) : null;

    private static MealSlot SlotAt(int hour) => hour switch
    {
        < 11 => MealSlot.Breakfast,
        < 15 => MealSlot.Lunch,
        _ => MealSlot.Dinner,
    };
}
