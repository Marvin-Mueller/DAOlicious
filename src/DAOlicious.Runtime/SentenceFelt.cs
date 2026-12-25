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

    private SentenceFelt(Complaints kinds, bool unwell, bool isOver, List<(int Start, int Length)> said, List<(int Start, int Length)> denied)
    {
        Kinds = kinds;
        Unwell = unwell;
        IsOver = isOver;
        Said = said;
        _denied = denied;
    }

    private enum State
    {
        Said = 0,
        Denied = 1,
        Over = 2,
    }

    /// <summary>The kinds it names.</summary>
    public Complaints Kinds { get; }

    /// <summary>Something was wrong, without a kind.</summary>
    public bool Unwell { get; }

    /// <summary>A complaint that was there and is gone: neither felt now nor a good day.</summary>
    public bool IsOver { get; }

    /// <summary>Where the complaints stand.</summary>
    public IReadOnlyList<(int Start, int Length)> Said { get; }

    /// <summary>The sentence names complaints.</summary>
    public bool HasComplaint => Said.Count > 0;

    /// <summary>It says that a complaint was not there.</summary>
    public bool HasDenied => _denied.Count > 0;

    /// <summary>Whether a denied complaint follows a word directly ("kein starkes Kopfweh").</summary>
    public bool IsDeniedAfter(int index) => _denied.Exists(d => d.Start == index + 1);

    /// <summary>Finds the complaints and takes their words.</summary>
    public static SentenceFelt Read(SentenceTokens tokens, DiaryWords words)
    {
        var found = words.Complaints.SelectMany(c => tokens.Find(c.Value).Select(f => (Kind: c.Key, Place: f))).ToList();
        found.AddRange(tokens.Find(words.Unwell).Select(f => (Complaints.None, f)));
        found.Sort((a, b) => a.Place.Start.CompareTo(b.Place.Start));

        var states = new State[found.Count];
        for (var i = 0; i < found.Count; i++)
        {
            var (start, length) = found[i].Place;
            var isDenied = IsDenied(tokens, words, start) || (i > 0 && states[i - 1] == State.Denied && GoesOn(tokens, words, [.. found.Skip(i - 1).Select(f => f.Place)]));
            var state = IsGone(tokens, words, start + length) ? State.Over : State.Said;
            states[i] = isDenied ? State.Denied : state;
        }

        List<(Complaints Kind, (int, int) Place)> Of(State state)
        {
            return [.. found.Where((_, i) => states[i] == state)];
        }

        var said = Of(State.Said);
        return new SentenceFelt(
            said.Aggregate(Complaints.None, (all, f) => all | f.Kind),
            said.Exists(f => f.Kind == Complaints.None),
            Of(State.Over).Count > 0,
            said.ConvertAll(f => f.Place),
            Of(State.Denied).ConvertAll(f => f.Place));
    }

    /// <summary>"Kein Bauchweh", "nicht mehr müde": the negation stands before the word, with only small words between.</summary>
    public static bool IsDenied(SentenceTokens tokens, DiaryWords words, int start)
    {
        for (var i = start - 1; i >= 0 && !tokens.BreaksBefore(i + 1); i--)
        {
            // Two words at most ("don't" is "don" and "t").
            if (tokens.Is(i, words.No) || tokens.LengthAt(i - 1, words.No) == 2)
            {
                return true;
            }

            if (tokens.IsTaken(i) || !IsSmall(tokens, words, i))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the negation of the first complaint reaches the second: "weder Bauchweh noch Kopfweh",
    /// "kein Bauchweh, Kopfweh oder Schwindel". Without "oder" the next one is felt: "kein Bauchweh, müde".
    /// </summary>
    private static bool GoesOn(SentenceTokens tokens, DiaryWords words, List<(int Start, int Length)> places)
    {
        for (var p = 1; p < places.Count; p++)
        {
            var from = places[p - 1].Start + places[p - 1].Length;
            var between = Enumerable.Range(from, Math.Max(0, places[p].Start - from)).ToList();
            if (between.Exists(i => !tokens.Is(i, words.Or) && !IsSmall(tokens, words, i)))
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
        tokens.Is(index, words.Between) || words.Strength.Values.Any(w => tokens.Is(index, w));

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
