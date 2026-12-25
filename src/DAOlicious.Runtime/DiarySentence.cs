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
    DayFactors Factors)
{
    /// <summary>The sentence tells of complaints.</summary>
    public bool HasComplaint => Complaints != Complaints.None || Unwell;

    /// <summary>Nothing in the sentence was understood.</summary>
    public bool IsEmpty => !HasComplaint && !Good && Food is null && !Ate && Factors == DayFactors.None;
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
        var saidGood = tokens.Find(words.Good).Select(g => g.Start).Where(g => !SentenceFelt.IsDenied(tokens, words, g)).ToList();
        List<int> wellAt = [.. saidGood, .. felt.Denied.Select(d => d.Start)];
        var strength = StrengthNear(tokens, words, felt);
        var times = SentenceTimes.Read(tokens, words);
        var factors = Factors(tokens, words);
        var (food, foodAt, ate) = SentenceFood.Read(tokens, words, isFood, felt.HasComplaint || felt.HasDenied, times, wellAt);

        // Only a clear sentence is a good day: its meals then count as tolerated.
        var good = !felt.HasComplaint && !felt.IsOver
            && (saidGood.Count > 0 || felt.HasDenied || (food is null && !ate && SaysOnly(tokens, words)))
            && !times.IsPartOfADay(now) && !IsLimited(tokens, words, isFood)
            && !LeavesDoubt(tokens, words, food, isFood, felt);
        if (good)
        {
            times.ForgetStart();
        }

        var (complaintAt, mealAt) = times.Resolve(now, felt.HasComplaint || good ? felt.Said.Select(f => f.Start).DefaultIfEmpty(tokens.Count).Min() : null, foodAt, eatenAt, felt.HasComplaint ? wellAt : []);
        return new SentenceReading(felt.Kinds, strength, felt.Unwell, good, complaintAt, food?.Text, ate, times.Meal, mealAt, factors);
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
                    if (!SentenceFelt.IsDenied(tokens, words, i))
                    {
                        strength = Math.Max(strength, value);
                    }
                    else if (!felt.IsDeniedAfter(i))
                    {
                        // "Aber nicht stark".
                        strength = Math.Max(strength, 1);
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
                if (tokens.LengthAt(i, patterns) is > 0 and var length && !tokens.IsTaken(i) && !SentenceFelt.IsDenied(tokens, words, i))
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

    /// <summary>"Gut" or "Heute super": nothing else is in the sentence.</summary>
    private static bool SaysOnly(SentenceTokens tokens, DiaryWords words)
    {
        var rest = Enumerable.Range(0, tokens.Count).Where(i => !tokens.IsTaken(i)).ToList();
        return rest.Exists(i => tokens.Is(i, words.GoodAlone))
            && rest.TrueForAll(i => tokens.Is(i, words.GoodAlone) || tokens.Is(i, words.Edge) || words.Strength.Values.Any(w => tokens.Is(i, w)))
            && !rest.Exists(i => tokens.Is(i, words.No));
    }

    /// <summary>"Alles gut bis zum Znacht", "Pizza kaum vertragen", "etwas vertragen": good, but not all of it.</summary>
    private static bool IsLimited(SentenceTokens tokens, DiaryWords words, Func<string, bool> isFood)
    {
        // "Ein bisschen Wein", "etwas Käse", "leichtes Abendessen", "kein bisschen Bauchweh".
        bool IsOfSomethingElse(int i)
        {
            return isFood(tokens[i + 1]) || BelongsToMeal(tokens, words, i) || words.Factors.Values.Any(f => tokens.Is(i + 1, f)) || SentenceFelt.IsDenied(tokens, words, i);
        }

        // "Heute kein Kopfweh, gestern starkes".
        bool IsAlone(int i)
        {
            return (i + 1 == tokens.Count || tokens.BreaksBefore(i + 1)) && words.Strength.Values.Any(w => tokens.Is(i, w));
        }

        return Enumerable.Range(0, tokens.Count).Any(i => !tokens.IsTaken(i)
            && (tokens.Is(i, words.Limits) || IsAlone(i) || (tokens.Is(i, words.Strength[1]) && !IsOfSomethingElse(i))));
    }

    /// <summary>
    /// Whether the sentence says more than was understood: words nothing explains ("mein Bauch drückt"),
    /// or anything at all behind "aber". Then nobody can tell whether the day was good.
    /// </summary>
    private static bool LeavesDoubt(SentenceTokens tokens, DiaryWords words, EatenFood? food, Func<string, bool> isFood, SentenceFelt felt)
    {
        // "Kein Alkohol und alles gut".
        bool IsFactor(int i)
        {
            return words.Factors.Values.Any(f => tokens.Is(i, f));
        }

        // "Kein Bauchweh", but not "gut war es nicht".
        bool IsNegation(int i)
        {
            return (tokens.Is(i, words.No) || tokens.LengthAt(i - 1, words.No) == 2) && felt.Denied.Any(d => d.Start > i && tokens.InOneClause(i, d.Start));
        }

        // "Zwei Stück Pizza".
        bool IsNumber(int i)
        {
            return words.Numbers.Values.Any(n => tokens.Is(i, n)) || char.IsAsciiDigit(tokens[i][0]);
        }

        bool IsSmall(int i)
        {
            return tokens.IsTaken(i) || tokens.Is(i, words.Edge) || tokens.Is(i, words.Between) || tokens.Is(i, words.GoodAlone) || tokens.Is(i, words.But)
                || IsFactor(i) || (tokens.Is(i, words.No) && IsFactor(i + 1))
                || words.Strength.Values.Any(w => tokens.Is(i, w)) || IsNumber(i) || IsNegation(i) || (felt.HasDenied && tokens.Is(i, words.Or));
        }

        var open = Enumerable.Range(0, tokens.Count).Where(i => !IsSmall(i)).ToList();
        var but = Enumerable.Range(0, tokens.Count).FirstOrDefault(i => tokens.Is(i, words.But), tokens.Count);
        // No list knows every dish, so one unknown word may be its name, but not beside a known food
        // ("Pizza komisch") and only where the sentence says that it was eaten.
        var mayBeUnknown = food is { IsNamed: true } && !food.Words.Any(i => isFood(tokens[i])) ? 1 : 0;
        return open.Exists(i => i > but || food?.Words.Contains(i) != true) || open.Count(i => !isFood(tokens[i])) > mayBeUnknown;
    }
}
