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

        var tokens = new SentenceTokens(text);
        var (complaints, where, denied) = Felt(tokens, words);
        var unwell = tokens.Find(words.Unwell);
        var unwellSaid = unwell.Where(u => !IsDenied(tokens, words, u.Start, u.Length)).ToList();
        var good = tokens.Find(words.Good).Any(g => !IsDenied(tokens, words, g.Start, g.Length));
        where.AddRange(unwellSaid.Select(u => u.Start));
        var hasComplaint = where.Count > 0;
        var strength = StrengthNear(tokens, words, where);
        var times = SentenceTimes.Read(tokens, words);
        var factors = Factors(tokens, words);
        var (food, foodAt, ate) = SentenceFood.Read(tokens, words, isFood, hasComplaint, times);

        good = !hasComplaint && (good || denied || unwell.Count > unwellSaid.Count || (food is null && !ate && SaysOnly(tokens, words)));
        var (complaintAt, mealAt) = times.Resolve(now, hasComplaint || good ? where.DefaultIfEmpty(tokens.Count).Min() : null, foodAt, eatenAt);
        return new SentenceReading(complaints, strength, unwellSaid.Count > 0, good, complaintAt, food, ate, times.Meal, mealAt, factors);
    }

    private static (Complaints Kinds, List<int> Where, bool Denied) Felt(SentenceTokens tokens, DiaryWords words)
    {
        var found = words.Complaints.SelectMany(c => tokens.Find(c.Value).Select(f => (Kind: c.Key, f.Start, f.Length))).OrderBy(f => f.Start).ToList();
        var said = found.Where(f => !IsDenied(tokens, words, f.Start, f.Length)).ToList();
        return (said.Aggregate(Complaints.None, (all, f) => all | f.Kind), [.. said.Select(f => f.Start)], said.Count < found.Count);
    }

    /// <summary>
    /// "Kein Bauchweh", "nicht mehr müde", "weder" lists and "Bauchweh ist weg": the negation stands
    /// before the word, with only small words or other complaints between.
    /// </summary>
    private static bool IsDenied(SentenceTokens tokens, DiaryWords words, int start, int length)
    {
        for (var i = start + length; i < start + length + NearWords; i++)
        {
            if (tokens.Is(i, words.Over))
            {
                return true;
            }
        }

        for (var i = start - 1; i >= 0; i--)
        {
            // Two words at most ("don't" is "don" and "t").
            if (tokens.Is(i, words.No) || tokens.LengthAt(i - 1, words.No) == 2)
            {
                return true;
            }

            if (!tokens.IsTaken(i) && !tokens.Is(i, words.Between) && !words.Strength.Values.Any(w => tokens.Is(i, w)))
            {
                return false;
            }
        }

        return false;
    }

    private static int StrengthNear(SentenceTokens tokens, DiaryWords words, List<int> where)
    {
        var strength = 0;
        foreach (var (value, patterns) in words.Strength)
        {
            for (var i = 0; i < tokens.Count; i++)
            {
                if (!tokens.IsTaken(i) && tokens.Is(i, patterns) && where.Exists(w => Math.Abs(w - i) <= NearWords) && !BelongsToMeal(tokens, words, i))
                {
                    tokens.Take(i, 1);
                    strength = Math.Max(strength, value);
                }
            }
        }

        return strength;
    }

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
                if (tokens.LengthAt(i, patterns) is > 0 and var length && !tokens.IsTaken(i) && !IsDenied(tokens, words, i, length))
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
}
