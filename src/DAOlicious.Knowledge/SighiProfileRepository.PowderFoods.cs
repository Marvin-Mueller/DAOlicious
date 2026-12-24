using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>The foods in the name of a powder, paste or cube.</summary>
public sealed partial class SighiProfileRepository
{
    /// <param name="Front">"tomaten" of "Tomaten-Paprika-Paste".</param>
    /// <param name="Last">"paprika"; null for any name that is no powder.</param>
    public sealed record PowderFoods(IReadOnlyList<string> Front, string? Last);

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

            if (!isLast && !words[i + 1].BehindSlash && !IsLeftOut(words, i + 1)
                && WithItsE(words[i].Word + words[i + 1].Word) is var joined
                && (Known(joined) is not null || IsPlantMilk(words[i].Word, words[i + 1].Word) || isOwnFood(words[i].Word, joined)))
            {
                if (i + 1 == words.Count - 1)
                {
                    return new(front, Named(joined));
                }

                front.Add(Named(joined));
                i++;
            }
            else if (!isLast && (words[i].InCompound || Known(words[i].Word) is not null))
            {
                front.Add(Named(words[i].Word));
            }
        }

        return new(front, Named(words[^1].Word));

        string Named(string word) => Known(word + ending) is not null ? word + ending : WithItsE(word);
    }

    /// <summary>"Soja Milch-Pulver" is one food even when no list has its milk: next to the soy it holds no dairy milk.</summary>
    private static bool IsPlantMilk(string first, string second) =>
        IsPlantBase(first) && (second == "milch" || PlantProductForms.Contains(second, StringComparer.Ordinal));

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

    [GeneratedRegex(@"\s*/\s*|\s+[-–]\s+")]
    private static partial Regex SpacedSeparator();

    [GeneratedRegex(@"^(?:(?:frei|los|arm)(?:e[mnrs]?)?|ersatz|\p{L}+freie[mnrs]?)$")]
    private static partial Regex LeavesOut();
}
