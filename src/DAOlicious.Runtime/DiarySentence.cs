using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>What a diary sentence says; a proposal the person checks before anything is stored.</summary>
/// <param name="Complaints">The complaints it names.</param>
/// <param name="Strength">1 to 3, or 0 when it does not say.</param>
/// <param name="Unwell">Something was wrong, but it does not say what.</param>
/// <param name="Good">It went well: no complaints.</param>
/// <param name="ComplaintAt">When it was felt (local), or the day that went well.</param>
/// <param name="Food">What was eaten, in the person's words; null when it does not say.</param>
/// <param name="Ate">It says that something was eaten.</param>
/// <param name="Meal">The meal it names.</param>
/// <param name="MealAt">When it was eaten (local).</param>
/// <param name="Factors">What else played a part that day.</param>
/// <param name="MaybeGood">It says that something went well, but not clearly that the whole day did.</param>
/// <param name="KnowsMealTime">It says itself when it was eaten; otherwise <paramref name="MealAt"/> is a guess.</param>
public sealed record SentenceReading(
    Complaints Complaints,
    int Strength,
    bool Unwell,
    bool Good,
    DateTime ComplaintAt,
    string? Food,
    bool Ate,
    MealSlot? Meal,
    DateTime MealAt,
    DayFactors Factors,
    bool MaybeGood,
    bool KnowsMealTime)
{
    /// <summary>The sentence tells of complaints.</summary>
    public bool HasComplaint => Complaints != Complaints.None || Unwell;

    /// <summary>Nothing in the sentence was understood.</summary>
    public bool IsEmpty => !HasComplaint && !Good && !MaybeGood && Food is null && !Ate && Factors == DayFactors.None;
}

/// <summary>
/// Understands one diary sentence ("Bauchweh nach dem Abendessen") by fixed words
/// (<see cref="DiaryWords"/>, docs/features/diary-sentence.md). Pure and the same every time: no
/// model, no network, so the sentence stays on the household's server. It only sorts what the
/// person wrote and never says what caused a complaint.
/// </summary>
public static class DiarySentence
{
    private const int NearWords = 3;

    /// <summary>Reads a sentence.</summary>
    /// <param name="text">What the person wrote or dictated.</param>
    /// <param name="words">The words of the person's language.</param>
    /// <param name="now">Local time; nothing is placed later.</param>
    /// <param name="isFood">Whether a word is a food or a dish of the household.</param>
    /// <param name="eatenAt">When the person logged a meal of a day (the last one without a meal name), if they did.</param>
    public static SentenceReading Read(
        string text, DiaryWords words, DateTime now, Func<string, bool> isFood, Func<DateOnly, MealSlot?, DateTime?> eatenAt)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(isFood);
        ArgumentNullException.ThrowIfNull(eatenAt);

        var tokens = new SentenceTokens(text, [.. words.No, .. words.But]);
        var felt = SentenceFelt.Read(tokens, words);
        var goods = tokens.Find(words.Good).Select(g => g.Start).ToLookup(g => SentenceFelt.IsDenied(tokens, words, g));
        List<int> saidGood = [.. goods[false]];
        List<int> wellAt = [.. saidGood, .. felt.Denied.Select(d => d.Start)];
        var strength = StrengthNear(tokens, words, felt);
        var times = SentenceTimes.Read(tokens, words);
        var factors = Factors(tokens, words);
        var (food, foodAt, ate) = SentenceFood.Read(tokens, words, isFood, felt.HasComplaint || felt.HasDenied, times, wellAt);

        var day = new SentenceGoodDay(tokens, words, felt, saidGood, food, isFood);
        var good = !goods[true].Any() && day.IsClear(times, factors, ate, now);
        if (good)
        {
            times.ForgetStart();
        }

        int? feltAt = felt.HasComplaint ? felt.Said.Min(f => f.Start) : null;
        var (complaintAt, mealAt, knowsMealTime) = times.Resolve(now, good ? day.Start : feltAt, foodAt, eatenAt, felt.HasComplaint ? wellAt : []);
        return new SentenceReading(
            felt.Kinds, strength, felt.Unwell, good, complaintAt, food?.Text, ate, times.Meal, mealAt, factors,
            !good && !felt.HasComplaint && !felt.IsOver && wellAt.Count > 0, knowsMealTime);
    }

    private static int StrengthNear(SentenceTokens tokens, DiaryWords words, SentenceFelt felt)
    {
        var strength = felt.IsMild ? 1 : 0;
        var used = new List<int>();
        foreach (var (value, patterns) in words.Strength)
        {
            for (var i = 0; i < tokens.Count; i++)
            {
                if (!tokens.IsTaken(i) && tokens.LengthAt(i, patterns) is > 0 and var length && felt.Said.Any(f => Math.Min(Distance(f, i), Distance(f, i + length - 1)) <= NearWords) && !BelongsToMeal(tokens, words, i))
                {
                    if (!SentenceFelt.IsDenied(tokens, words, i) && !felt.IsMildBefore(i))
                    {
                        strength = Math.Max(strength, value);
                    }
                    else if (!felt.IsDeniedAfter(i))
                    {
                        // "Aber nicht stark" is mild, "nicht wenig" is not.
                        strength = Math.Max(strength, SentenceFelt.IsMoreThanWeak(tokens, words, i) ? 2 : 1);
                    }

                    used.Add(i);
                }
            }
        }

        // Only now: "nicht sehr stark" needs all its words.
        used.ForEach(i => tokens.Take(i, 1));
        return strength;
    }

    private static int Distance((int Start, int Length) complaint, int index) =>
        index < complaint.Start ? complaint.Start - index : Math.Max(0, index - (complaint.Start + complaint.Length - 1));

    /// <summary>"Leichtes Abendessen" says nothing about the complaint.</summary>
    private static bool BelongsToMeal(SentenceTokens tokens, DiaryWords words, int index) =>
        words.Meals.Values.Append(words.Food).Any(m => tokens.Is(index + 1, m));

    private static DayFactors Factors(SentenceTokens tokens, DiaryWords words)
    {
        var factors = DayFactors.None;
        foreach (var (factor, patterns) in words.Factors)
        {
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens.LengthAt(i, patterns) is > 0 and var length && !tokens.IsTaken(i) && !IsDeniedMark(tokens, words, i))
                {
                    factors |= factor;
                    if (factor != DayFactors.Alcohol)
                    {
                        // A glass of wine is part of the meal as well.
                        tokens.Take(i, length);
                    }
                }
            }
        }

        return factors;
    }

    /// <summary>"Kein Wein", and the next one of its list: "weder Käse noch Wein", "kein Wein oder Bier", "ohne Stress und Wein".</summary>
    private static bool IsDeniedMark(SentenceTokens tokens, DiaryWords words, int index)
    {
        var isNext = !tokens.BreaksBefore(index) && SentenceFelt.IsJoiner(tokens, words, index - 1);
        return SentenceFelt.IsDenied(tokens, words, index)
            || (isNext && SentenceFelt.IsBehindNeither(tokens, words, index - 1))
            || ((isNext || IsNextWithAnd(tokens, words, index)) && !tokens.BreaksBefore(index - 1)
                && Enumerable.Range(0, index - 1).Any(i => words.Factors.Values.Any(f => i + tokens.LengthAt(i, f) == index - 1) && IsDeniedMark(tokens, words, i)));
    }

    /// <summary>
    /// "Kein Wein und Bier" and "ohne Stress und Wein" are one list. "Kein Sport und Wein getrunken" is two
    /// statements, and a mark that gets lost would let the day's meals count.
    /// </summary>
    private static bool IsNextWithAnd(SentenceTokens tokens, DiaryWords words, int index)
    {
        if (tokens.BreaksBefore(index) || !tokens.Is(index - 1, words.And))
        {
            return false;
        }

        var isSameMark = words.Factors.Values.Any(f => tokens.Is(index, f) && Enumerable.Range(0, index - 1).Any(i => i + tokens.LengthAt(i, f) == index - 1));
        var negation = Enumerable.Range(0, index).LastOrDefault(i => tokens.Is(i, words.No), -1);
        var isHad = Enumerable.Range(index, tokens.Count - index).Any(i => tokens.InOneClause(index, i)
            && (tokens.Is(i, words.Ate) || words.Meals.Values.Any(m => tokens.Is(i, m))));
        return isSameMark || (tokens.Is(negation, words.Without) && !isHad);
    }
}
