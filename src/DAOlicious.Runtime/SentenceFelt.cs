using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// The complaints of a diary sentence, and which of them it denies. A complaint that is read as
/// "none" would make the day's meals count as tolerated, so a negation only reaches what clearly
/// belongs to it.
/// </summary>
internal sealed class SentenceFelt
{
    private const int NearWords = 3;

    private readonly List<(int Start, int Length)> _denied;

    private readonly List<(int Start, int Length)> _mild;

    private readonly HashSet<int> _negations;

    private SentenceFelt(
        Complaints kinds, bool unwell, bool isOver, List<(int Start, int Length)> mild, List<(int Start, int Length)> said, List<(int Start, int Length)> denied, HashSet<int> negations)
    {
        Kinds = kinds;
        Unwell = unwell;
        IsOver = isOver;
        _mild = mild;
        Said = said;
        _denied = denied;
        _negations = negations;
    }

    private enum State
    {
        Said = 0,
        Denied = 1,
        Over = 2,
        Mild = 3,
    }

    private enum Negation
    {
        None = 0,
        Complaint = 1,
        Degree = 2,

        /// <summary>"Nicht ohne Bauchweh", "nicht wenig Bauchweh": it was there.</summary>
        Undone = 3,
    }

    /// <summary>The kinds it names.</summary>
    public Complaints Kinds { get; }

    /// <summary>Something was wrong, without a kind.</summary>
    public bool Unwell { get; }

    /// <summary>A complaint that was there and is gone: neither felt now nor a good day.</summary>
    public bool IsOver { get; }

    /// <summary>Only the strength of a complaint is denied ("kein starkes Bauchweh"): it was there, but mild.</summary>
    public bool IsMild => _mild.Count > 0;

    /// <summary>Where the complaints stand.</summary>
    public IReadOnlyList<(int Start, int Length)> Said { get; }

    /// <summary>The sentence names complaints.</summary>
    public bool HasComplaint => Said.Count > 0;

    /// <summary>It says that a complaint was not there.</summary>
    public bool HasDenied => _denied.Count > 0;

    /// <summary>Where the denied complaints stand.</summary>
    public IReadOnlyList<(int Start, int Length)> Denied => _denied;

    /// <summary>Whether a negation is the one that denies a complaint. One left over says something else.</summary>
    public bool IsNegation(int index) => _negations.Contains(index);

    /// <summary>Whether a denied complaint follows a word directly ("kein starkes Kopfweh").</summary>
    public bool IsDeniedAfter(int index) => _denied.Exists(d => d.Start == index + 1);

    /// <summary>Whether a word follows a complaint whose strength is denied ("sin dolor fuerte").</summary>
    public bool IsMildBefore(int index) => _mild.Exists(m => m.Start + m.Length == index);

    /// <summary>Finds the complaints and takes their words.</summary>
    public static SentenceFelt Read(SentenceTokens tokens, DiaryWords words)
    {
        var found = words.Complaints.SelectMany(c => tokens.Find(c.Value).Select(f => (Kind: c.Key, Place: f))).ToList();
        found.AddRange(tokens.Find(words.Unwell).Select(f => (Complaints.None, f)));
        found.Sort((a, b) => a.Place.Start.CompareTo(b.Place.Start));

        var states = new State[found.Count];
        var negations = new HashSet<int>();
        for (var i = 0; i < found.Count; i++)
        {
            var (start, length) = found[i].Place;
            var (negation, at) = NegationOf(tokens, words, start);
            if (negation == Negation.None && i > 0 && states[i - 1] is State.Denied or State.Mild && GoesOn(tokens, words, [.. found.Skip(i - 1).Select(f => f.Place)]))
            {
                var from = found[i - 1].Place.Start + found[i - 1].Place.Length;
                negation = Enumerable.Range(from, Math.Max(0, start - from)).Any(w => IsDegree(tokens, words, w)) ? Negation.Degree : Negation.Complaint;
            }

            if (negation == Negation.None)
            {
                negation = AfterNeither(tokens, words, start);
            }

            if (negation == Negation.Complaint && HasDegree(tokens, words, start, length))
            {
                negation = Negation.Degree;
            }

            states[i] = negation switch
            {
                Negation.Complaint => State.Denied,
                _ when IsGone(tokens, words, start + length) => State.Over,
                Negation.Degree => State.Mild,
                Negation.None or Negation.Undone or _ => State.Said,
            };

            if (states[i] == State.Denied && at is { } no)
            {
                negations.UnionWith(NegationWords(tokens, words, no));
            }
        }

        List<(Complaints Kind, (int, int) Place)> Of(params State[] wanted)
        {
            return [.. found.Where((_, i) => wanted.Contains(states[i]))];
        }

        var said = Of(State.Said, State.Mild);
        return new SentenceFelt(
            said.Aggregate(Complaints.None, (all, f) => all | f.Kind),
            said.Exists(f => f.Kind == Complaints.None),
            Of(State.Over).Count > 0,
            Of(State.Mild).ConvertAll(f => f.Place),
            said.ConvertAll(f => f.Place),
            Of(State.Denied).ConvertAll(f => f.Place),
            negations);
    }

    /// <summary>"Kein Bauchweh", "nicht mehr müde": the negation stands before the word, with only small words between.</summary>
    public static bool IsDenied(SentenceTokens tokens, DiaryWords words, int start) =>
        NegationOf(tokens, words, start).Kind is Negation.Complaint or Negation.Degree;

    /// <summary>"Nicht wenig", "kein leichtes": a small strength that is denied.</summary>
    public static bool IsMoreThanWeak(SentenceTokens tokens, DiaryWords words, int index) =>
        IsWeak(tokens, words, index) && IsDenied(tokens, words, index);

    /// <summary>"Nicht gegessen", but not "nicht so viel gegessen".</summary>
    public static bool IsDeniedAltogether(SentenceTokens tokens, DiaryWords words, int start) => NegationOf(tokens, words, start).Kind == Negation.Complaint;

    /// <summary>
    /// What a negation in front of a word reaches, and where it starts: "kein starkes Bauchweh" denies the
    /// strength, not the complaint.
    /// </summary>
    private static (Negation Kind, int? At) NegationOf(SentenceTokens tokens, DiaryWords words, int start)
    {
        var isDegree = false;
        var isWeak = false;
        for (var i = start - 1; i >= 0 && !tokens.BreaksBefore(i + 1); i--)
        {
            // Two words at most ("don't" is "don" and "t").
            var at = tokens.LengthAt(i - 1, words.No) == 2 ? i - 1 : i;
            if (at < i || tokens.Is(i, words.No))
            {
                return (isWeak || IsTwice(tokens, words, at) ? Negation.Undone : Reach(isDegree), at);
            }

            if (tokens.IsTaken(i) || !IsSmall(tokens, words, i))
            {
                return (Negation.None, null);
            }

            isDegree |= IsDegree(tokens, words, i);
            isWeak |= IsWeak(tokens, words, i);
        }

        return (Negation.None, null);
    }

    private static Negation Reach(bool isDegree) => isDegree ? Negation.Degree : Negation.Complaint;

    /// <summary>"Nie ohne Bauchweh", "kein Käse ohne Bauchweh", but not "nichts gegessen und ohne Bauchweh".</summary>
    private static bool IsTwice(SentenceTokens tokens, DiaryWords words, int without)
    {
        if (!tokens.Is(without, words.Without))
        {
            return false;
        }

        for (var i = without - 1; i >= 0 && !tokens.BreaksBefore(i + 1) && !tokens.Is(i, words.And); i--)
        {
            if (tokens.Is(i, words.No))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The words of a negation, with the earlier ones it only repeats ("no tengo ningún dolor").</summary>
    private static IEnumerable<int> NegationWords(SentenceTokens tokens, DiaryWords words, int at)
    {
        var own = Enumerable.Range(at, tokens.LengthAt(at, words.No));
        return tokens.Is(at, words.Agreeing)
            ? own.Concat(Enumerable.Range(0, at).Where(i => tokens.Is(i, words.No) && !tokens.Is(i, words.Without) && tokens.InOneClause(i, at)))
            : own;
    }

    /// <summary>"Weder schlecht noch schwindlig": the "noch" denies what follows, whatever stood before it.</summary>
    private static Negation AfterNeither(SentenceTokens tokens, DiaryWords words, int start)
    {
        var isDegree = false;
        for (var i = start - 1; i >= 0 && !tokens.BreaksBefore(i + 1) && !tokens.IsTaken(i); i--)
        {
            if (tokens.Is(i, words.Or))
            {
                return IsSecondHalf(tokens, words, i) ? Reach(isDegree) : Negation.None;
            }

            if (!IsSmall(tokens, words, i) || IsWeak(tokens, words, i))
            {
                return Negation.None;
            }

            isDegree |= IsDegree(tokens, words, i);
        }

        return Negation.None;
    }

    /// <summary>
    /// Whether a "noch" belongs to a "weder" before it. "Weder gegessen noch geschlafen und noch müde": behind the
    /// "und" of a finished pair it only means "still".
    /// </summary>
    private static bool IsSecondHalf(SentenceTokens tokens, DiaryWords words, int or)
    {
        var before = Enumerable.Range(0, or).Where(i => tokens.InOneClause(i, or)).ToList();
        var neither = before.FindLastIndex(i => tokens.Is(i, words.Neither));
        if (neither < 0 || tokens.Is(or - 1, words.And))
        {
            return false;
        }

        var pair = before.FindIndex(neither, i => tokens.Is(i, words.Or));
        return pair < 0 || !before.Skip(pair).Any(i => tokens.Is(i, words.And));
    }

    /// <summary>A strength inside or behind the complaint: "no me duele mucho la cabeza", "no tengo dolor de cabeza fuerte".</summary>
    private static bool HasDegree(SentenceTokens tokens, DiaryWords words, int start, int length)
    {
        var end = start + length;
        if (Enumerable.Range(start, length).Any(i => !tokens.IsTaken(i) && IsDegree(tokens, words, i)))
        {
            return true;
        }

        var next = end;
        while (next < tokens.Count && !tokens.BreaksBefore(next) && IsStrong(tokens, words, next))
        {
            next++;
        }

        // "Kein Bauchweh, sehr müde" without the comma: the strength belongs to what follows.
        return next > end
            && (next == tokens.Count || tokens.BreaksBefore(next) || !(tokens.IsTaken(next) || tokens.Is(next, words.Good) || tokens.Is(next, words.GoodAlone)));
    }

    /// <summary>A word that says how strong something is, more than a little; "nicht wirklich" is a plain "nicht".</summary>
    private static bool IsDegree(SentenceTokens tokens, DiaryWords words, int index) =>
        !tokens.Is(index, words.Between) && (tokens.Is(index, words.Degree) || IsStrong(tokens, words, index));

    /// <summary>
    /// A small strength. "Nicht wenig" and "kein leichtes" mean more than that, so they never deny a complaint; only
    /// "kein bisschen" does.
    /// </summary>
    private static bool IsWeak(SentenceTokens tokens, DiaryWords words, int index) =>
        tokens.Is(index, words.Strength[1]) && !tokens.Is(index, words.Least);

    private static bool IsStrong(SentenceTokens tokens, DiaryWords words, int index) =>
        words.Strength.Any(s => s.Key > 1 && tokens.Is(index, s.Value));

    /// <summary>
    /// Whether the negation of the first complaint reaches the second: "weder Bauchweh noch Kopfweh",
    /// "kein Bauchweh, Kopfweh oder Schwindel". Without "oder" the next one is felt: "kein Bauchweh, müde".
    /// </summary>
    private static bool GoesOn(SentenceTokens tokens, DiaryWords words, List<(int Start, int Length)> places)
    {
        for (var p = 1; p < places.Count; p++)
        {
            var from = places[p - 1].Start + places[p - 1].Length;
            if (places[p].Start < from)
            {
                // "No me duele por los gases la barriga": the gas stands inside the denied pain and was there.
                return false;
            }

            var between = Enumerable.Range(from, places[p].Start - from).ToList();
            if (between.Exists(i => !tokens.Is(i, words.Or) && (!IsSmall(tokens, words, i) || IsWeak(tokens, words, i))))
            {
                return false;
            }

            if (between.Exists(i => tokens.Is(i, words.Or)))
            {
                return true;
            }

            if (!Enumerable.Range(from, places[p].Start - from + 1).Any(tokens.BreaksBefore))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsSmall(SentenceTokens tokens, DiaryWords words, int index) =>
        tokens.Is(index, words.Between) || tokens.Is(index, words.Degree) || words.Strength.Values.Any(w => tokens.Is(index, w));

    /// <summary>"Bauchweh ist weg", "Kopfweh vorbei"; not "geht nicht weg" and not "auf dem Weg".</summary>
    private static bool IsGone(SentenceTokens tokens, DiaryWords words, int end)
    {
        for (var i = end; i <= end + NearWords && i < tokens.Count && !tokens.BreaksBefore(i); i++)
        {
            if (tokens.Is(i, words.Over))
            {
                return i > end || i + 1 == tokens.Count || tokens.BreaksBefore(i + 1);
            }

            if (!tokens.Is(i, words.OverLinks))
            {
                return false;
            }
        }

        return false;
    }
}
