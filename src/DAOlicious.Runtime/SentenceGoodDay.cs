using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Whether a diary sentence clearly tells of a good day. "Ohne Beschwerden" makes the day's meals count
/// as tolerated, so this asks the other way round than the rest of the reading: every word must be one
/// that a good day may hold (<see cref="DiaryWords.Plain"/>, a day, what was eaten), and anything else
/// leaves the answer to the person.
/// </summary>
/// <param name="tokens">The sentence, with times, complaints and food read.</param>
/// <param name="words">The words of the language.</param>
/// <param name="felt">The complaints it names or denies.</param>
/// <param name="saidGood">Where it says "alles gut", not denied.</param>
/// <param name="food">What was eaten.</param>
/// <param name="isFood">Whether a word is a food or a dish of the household.</param>
internal sealed class SentenceGoodDay(
    SentenceTokens tokens, DiaryWords words, SentenceFelt felt, IReadOnlyList<int> saidGood, EatenFood? food, Func<string, bool> isFood)
{
    /// <summary>Marks a good day may have. After a painkiller or with a fever "alles gut" says something else.</summary>
    private const DayFactors Harmless = DayFactors.Alcohol | DayFactors.Exercise | DayFactors.Stress;

    private readonly HashSet<int> _plain = [.. Enumerable.Range(0, tokens.Count).SelectMany(i => Enumerable.Range(i, tokens.LengthAt(i, words.Plain)))];

    /// <summary>Where the sentence says that it went well.</summary>
    private IReadOnlyList<int> Places { get; } = [.. saidGood, .. felt.Denied.Select(d => d.Start), .. Enumerable.Range(0, tokens.Count).Where(i => !tokens.IsTaken(i) && tokens.Is(i, words.GoodAlone))];

    /// <summary>The first place where it says so.</summary>
    public int Start => Places.Min();

    /// <summary>Whether the day was clearly good.</summary>
    /// <param name="times">The times of the sentence.</param>
    /// <param name="factors">The marks it names.</param>
    /// <param name="ate">Whether it says that something was eaten.</param>
    /// <param name="now">Local time.</param>
    public bool IsClear(SentenceTimes times, DayFactors factors, bool ate, DateTime now)
    {
        // "Gut" alone is only clear when the sentence is about nothing else.
        var isSaid = saidGood.Count > 0 || felt.HasDenied || (Places.Count > 0 && food is null && !ate && factors == DayFactors.None);
        return isSaid && !felt.HasComplaint && !felt.IsOver && (factors & ~Harmless) == DayFactors.None && !tokens.IsQuestion && !tokens.HasDoubtfulSign && !IsRuleWithout()
            && Enumerable.Range(0, tokens.Count).All(i => !tokens.Is(i, words.But) && IsExplained(i))
            && times.IsWholeDay(now, IsOfMeal);
    }

    /// <summary>
    /// "Nie Wein und Bier ohne Kopfweh": a negation about something else before the "ohne" of a complaint may
    /// turn it around, whatever stands between them. "Ohne Wein und ohne Kopfweh" only lists.
    /// </summary>
    private bool IsRuleWithout() =>
        Enumerable.Range(0, tokens.Count).Any(i => tokens.Is(i, words.Without) && felt.IsNegation(i)
            && Enumerable.Range(0, i).Any(n => tokens.Is(n, words.No) && !felt.IsNegation(n) && !(tokens.Is(n, words.Without) && tokens.Is(i - 1, words.And))));

    private bool IsExplained(int i) =>
        tokens.IsTaken(i) || _plain.Contains(i) || (tokens.Is(i, words.Since) && tokens.IsTaken(i + 1)) || tokens.Is(i, words.GoodAlone) || IsHarmless(i)
        || IsNegation(i) || IsInList(i) || IsAmount(i) || IsAfterFood(i) || IsEaten(i);

    private bool IsHarmless(int i) => words.Factors.Any(f => Harmless.HasFlag(f.Key) && tokens.Is(i, f.Value));

    /// <summary>
    /// "Kein Bauchweh", "kein Alkohol", but not "gut war es nicht". "Ohne Alkohol kein Kopfweh" may tell of a
    /// rule and not of this day.
    /// </summary>
    private bool IsNegation(int i) =>
        felt.IsNegation(i)
        || ((tokens.Is(i, words.No) || tokens.LengthAt(i - 1, words.No) == 2)
            && IsHarmless(i + 1) && !(tokens.Is(i, words.Without) && Places.Any(p => ReachesTo(i, p))));

    /// <summary>"Ohne Wein und Bier kein Kopfweh", but not "ohne Wein und kein Kopfweh".</summary>
    private bool ReachesTo(int without, int place) =>
        tokens.InOneClause(without, place)
        && !Enumerable.Range(0, place).Any(i => i > without && tokens.Is(i, words.And) && tokens.Is(i + 1, words.No));

    /// <summary>"Kein Bauchweh oder Kopfweh", but not "noch kein Bauchweh".</summary>
    private bool IsInList(int i) =>
        (SentenceFelt.IsJoiner(tokens, words, i) && felt.Denied.Any(d => d.Start < i) && felt.Denied.Any(d => d.Start > i))
        || (tokens.Is(i, words.Any) && SentenceFelt.IsJoiner(tokens, words, i - 1) && felt.IsDeniedAfter(i));

    /// <summary>"Zwei Stück Pizza", "ein bisschen Wein", "leichtes Abendessen", "kein bisschen Bauchweh".</summary>
    private bool IsAmount(int i)
    {
        var isNumber = words.Numbers.Values.Any(n => tokens.Is(i, n)) || char.IsAsciiDigit(tokens[i][0]);
        return isNumber
            ? Enumerable.Range(0, tokens.Count).Any(o => (IsHarmless(o) || food?.Words.Contains(o) == true) && tokens.InOneClause(i, o))
            : tokens.Is(i, words.Strength[1]) && !tokens.Is(i, words.Limits)
            && (isFood(tokens[i + 1]) || IsHarmless(i + 1) || tokens.Is(i + 1, words.Food) || words.Meals.Values.Any(m => tokens.Is(i + 1, m))
                || (IsNegation(i - 1) && felt.IsDeniedAfter(i)));
    }

    /// <summary>"Alles gut nach der Tomatensuppe"; "nach dem Termin" is only a part of the day.</summary>
    private bool IsAfterFood(int i)
    {
        var next = i + tokens.LengthAt(i, words.After);
        while (next > i && next < tokens.Count && _plain.Contains(next) && !isFood(tokens[next]))
        {
            next++;
        }

        return next > i && isFood(tokens[next]);
    }

    /// <summary>A known food, or the one unknown word the sentence says was eaten: no list knows every dish.</summary>
    private bool IsEaten(int i)
    {
        var isNamed = food?.Words.Contains(i) == true && !tokens.Is(i, words.Limits);
        return isFood(tokens[i]) || (isNamed
            && food!.Words.All(w => w == i || _plain.Contains(w) || IsAmount(w))
            && Enumerable.Range(0, tokens.Count).Any(v => tokens.Is(v, words.Ate) && tokens.InOneClause(v, i)));
    }

    /// <summary>
    /// Whether a time says when something was eaten ("Pizza um 12 gegessen, alles gut") and not when it was
    /// good ("um 12 alles gut"): both stand in parts of their own, or "gegessen" stands between them.
    /// </summary>
    private bool IsOfMeal(int time)
    {
        var isMeal = words.Meals.Values.Any(m => tokens.Is(time, m));
        if (isMeal && Places.Any(p => tokens.Is(p, words.Tolerated) && tokens.InOneClause(time, p)))
        {
            return true;
        }

        var part = Enumerable.Range(0, tokens.Count).Where(i => InOnePart(time, i)).ToList();
        return (isMeal || part.Exists(i => tokens.Is(i, words.Ate) || isFood(tokens[i]) || food?.Words.Contains(i) == true))
            && !part.Exists(i => tokens.Is(i, words.After))
            && !part.Exists(p => Places.Contains(p) && !Enumerable.Range(Math.Min(time, p), Math.Abs(time - p)).Any(v => tokens.Is(v, words.Ate)));
    }

    private bool InOnePart(int one, int other) =>
        tokens.InOneClause(one, other) && !Enumerable.Range(Math.Min(one, other), Math.Abs(one - other)).Any(i => tokens.Is(i, words.And));
}
