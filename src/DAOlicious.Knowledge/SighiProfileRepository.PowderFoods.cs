using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>The foods in the name of a powder, paste or cube.</summary>
/// <param name="Front">"tomaten" of "Tomaten-Paprika-Paste".</param>
/// <param name="Last">"paprika"; null for any name that is no powder.</param>
public sealed record PowderFoods(IReadOnlyList<string> Front, string? Last);

/// <summary>Splits the name of a powder, paste or cube into its foods.</summary>
public sealed partial class SighiProfileRepository
{
    /// <param name="Word">One word of the name.</param>
    /// <param name="Piece">Number of the hyphenated word it is part of.</param>
    /// <param name="InCompound">Whether a hyphen or slash joins it to others; a word on its own is mostly an adjective.</param>
    /// <param name="BehindSlash">"Butter/Milch" are two foods, "Butter-Milch" is one.</param>
    private sealed record PowderWord(string Word, int Piece, bool InCompound, bool BehindSlash);

    /// <summary>
    /// The foods of a powder, paste or cube, however they are joined ("Tomaten-Paprikapaste", "Tomaten/Paprika-Paste").
    /// Two words that are one food together are that food ("erdnussbutter" for "Erdnuss-Butter-Pulver"). A separate word
    /// counts only when it is listed: "glutenfreier" is no egg ("Eier"). A food whose powder has an entry of its own is
    /// named by that entry ("zwiebelpulver"), wherever it stands in the name.
    /// </summary>
    /// <param name="canonicalName">The name of the powder.</param>
    /// <param name="isOwnFood">Whether the other lists know a word and the one behind it as one food ("wein", "weintrauben").</param>
    public PowderFoods FoodsOfPowder(string canonicalName, Func<string, string, bool> isOwnFood)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(isOwnFood);
        var name = Normalize(canonicalName);
        if (NonHeadEndings.FirstOrDefault(e => name.EndsWith(e, StringComparison.Ordinal)) is not { } ending
            || WordsOfPowder(name[..^ending.Length]) is not { Count: > 0 } words)
        {
            return new([], null);
        }

        List<string> front = [];
        for (var i = 0; i < words.Count; i++)
        {
            var isLast = i == words.Count - 1;
            if (!isLast && IsLeftOut(words, i))
            {
                continue;
            }

            if (OneFoodFrom(words, i, ending, isOwnFood) is { } one)
            {
                i += one.Words - 1;
                if (i == words.Count - 1)
                {
                    return new(front, one.Food);
                }

                front.Add(one.Food);
            }
            else if (!isLast && (words[i].InCompound || Known(words[i].Word) is not null))
            {
                front.Add(Named(words[i].Word, ending));
            }
        }

        return new(front, Named(words[^1].Word, ending));
    }

    private string Named(string word, string ending) => Known(word + ending) is not null ? word + ending : WithItsE(word);

    /// <summary>
    /// The longest run of words from <paramref name="at"/> on that is one food, in the spelling the lists know: "agar-agar",
    /// "vanillepuddingpulver". "Rosa Pfeffer" is one too, although nobody rated it: its last word alone would be pepper.
    /// </summary>
    private (string Food, int Words)? OneFoodFrom(List<PowderWord> words, int at, string ending, Func<string, string, bool> isOwnFood)
    {
        var end = at + 1;
        while (end < words.Count && !words[end].BehindSlash && !IsLeftOut(words, end))
        {
            end++;
        }

        for (; end > at + 1; end--)
        {
            string[] run = [.. words[at..end].Select(w => w.Word)];
            var joined = string.Concat(run);
            if (NotPepper.Any(p => joined.StartsWith(p, StringComparison.Ordinal)))
            {
                return (joined, run.Length);
            }

            string[] spellings = [joined, string.Join('-', run), string.Join(' ', run)];
            if (spellings.Select(s => s + ending).FirstOrDefault(s => Known(s) is not null) is { } powder)
            {
                return (powder, run.Length);
            }

            if (spellings.Select(WithItsE).FirstOrDefault(s => Known(s) is not null || StapleKey(s) is not null || isOwnFood(run[0], s)) is { } food)
            {
                return (food, run.Length);
            }
        }

        return null;
    }

    private static List<PowderWord> WordsOfPowder(string name)
    {
        List<PowderWord> words = [];
        var piece = 0;
        foreach (var group in SpacedSeparator().Replace(name, "/").Trim(' ', '-', '/').Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = group.Split('/').Select(p => p.Split('-', StringSplitOptions.RemoveEmptyEntries)).ToList();
            var inCompound = pieces.Sum(p => p.Length) > 1;
            foreach (var (at, parts) in pieces.Index())
            {
                words.AddRange(parts.Select((w, i) => new PowderWord(w, piece, inCompound, at > 0 && i == 0)));
                piece++;
            }
        }

        return words;
    }

    /// <summary>
    /// "Tomaten-freie Paprika-Paste", "Kakao-Ersatz-Pulver" and "frei von Tomaten" hold none of the food. The word takes out
    /// everything its hyphens join in front of it ("Butter-Milch-freie"), or on its own the one word before it.
    /// </summary>
    private static bool IsLeftOut(List<PowderWord> words, int at)
    {
        var behind = words.FindIndex(at, w => LeavesOut().IsMatch(w.Word));
        var firstOfPiece = words.FindIndex(w => w.Piece == words[at].Piece);
        return behind == at
            || (behind > at && (words[behind].Piece == words[at].Piece
                || (behind == at + 1 && !words[behind].BehindSlash && !(behind + 1 < words.Count && words[behind + 1].Word == "von"))))
            || (firstOfPiece > 1 && words[firstOfPiece - 1].Word == "von" && words[firstOfPiece - 2].Word == "frei");
    }

    /// <summary>
    /// Where a powder word ends in a longer text: behind it may stand anything ("Speck-Käse-Würfel gekocht").
    /// </summary>
    public static IReadOnlyList<int> PowderEnds(string text) =>
        [.. PowderWordEnd().Matches(text).Select(m => m.Index + m.Length)];

    [GeneratedRegex(@"(?:pulver|paste|konzentrat|granulat|w(?:ü|ue)rfel|w(?:ü|ue)rfeli)(?![\p{L}-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PowderWordEnd();

    [GeneratedRegex(@"\s*/\s*|\s+[-–]\s+")]
    private static partial Regex SpacedSeparator();

    [GeneratedRegex(@"^(?:(?:frei|los|arm)(?:e[mnrs]?)?|ersatz|\p{L}+freie[mnrs]?)$")]
    private static partial Regex LeavesOut();
}
