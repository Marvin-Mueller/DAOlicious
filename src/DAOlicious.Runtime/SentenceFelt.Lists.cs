namespace DAOlicious.Data;

/// <summary>How far one negation reaches in a list: "weder Bauchweh noch Kopfweh", "kein Bauchweh, Kopfweh oder Schwindel".</summary>
internal sealed partial class SentenceFelt
{
    /// <summary>"Oder", and "noch" behind a "weder"; on its own "noch" says that something is still there.</summary>
    public static bool IsJoiner(SentenceTokens tokens, DiaryWords words, int index) =>
        tokens.Is(index, words.Or) && (!tokens.Is(index, words.Still) || IsBehindNeither(tokens, words, index));

    /// <summary>
    /// Whether the negation of the first complaint reaches the second. Only a plain list goes on: any other word
    /// or mark starts a statement of its own ("kein Bauchweh, bin müde oder schlapp", "kein Bauchweh. Kopfweh
    /// oder Migräne"), and without "oder" the next one is felt ("kein Bauchweh, müde").
    /// </summary>
    private static bool GoesOn(SentenceTokens tokens, DiaryWords words, List<(int Start, int Length)> places)
    {
        for (var p = 1; p < places.Count; p++)
        {
            var from = places[p - 1].Start + places[p - 1].Length;
            var start = places[p].Start;
            // "No me duele por los gases la barriga": the gas stands inside the denied pain and was there.
            if (start < from || !Enumerable.Range(from, start - from + 1).All(i => IsPlainGap(tokens, i)))
            {
                return false;
            }

            if (start > from)
            {
                return IsJoiner(tokens, words, from)
                    && Enumerable.Range(from + 1, start - from - 1).All(i => IsDegree(tokens, words, i) || tokens.Is(i, words.Any));
            }

            // "Kein Bauchweh, müde oder schlapp": "kein" fits a complaint by name, not how somebody is.
            if (!tokens.BreaksBefore(start) || tokens.Is(start, words.States) != tokens.Is(places[p - 1].Start, words.States))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsPlainGap(SentenceTokens tokens, int index) => tokens.Before(index).Trim(' ') is "" or ",";

    /// <summary>"Weder schlecht noch schwindlig": the "noch" denies what follows, whatever stood before it.</summary>
    private static Negation AfterNeither(SentenceTokens tokens, DiaryWords words, int start)
    {
        var isDegree = false;
        for (var i = start - 1; i >= 0 && !tokens.BreaksBefore(i + 1) && !tokens.IsTaken(i); i--)
        {
            if (tokens.Is(i, words.Or))
            {
                return IsBehindNeither(tokens, words, i) ? Reach(isDegree) : Negation.None;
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
    /// Whether a "noch" belongs to a "weder" before it, also behind a comma. "Weder gegessen noch geschlafen und
    /// noch müde": behind a finished pair it only means "still".
    /// </summary>
    private static bool IsBehindNeither(SentenceTokens tokens, DiaryWords words, int or)
    {
        var first = or;
        while (first > 0 && IsPlainGap(tokens, first))
        {
            first--;
        }

        var before = Enumerable.Range(first, or - first).ToList();
        var neither = before.FindLastIndex(i => tokens.Is(i, words.Neither));
        if (neither < 0 || tokens.Is(or - 1, words.And) || !(tokens.BreaksBefore(or) || tokens.InOneClause(before[neither], or)))
        {
            return false;
        }

        var pair = before.FindIndex(neither, i => tokens.Is(i, words.Or));
        return pair < 0 || (tokens.InOneClause(before[pair], or) && !before.Skip(pair).Any(i => tokens.Is(i, words.And)));
    }
}
