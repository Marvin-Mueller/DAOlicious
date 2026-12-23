using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What both words of a choice promise: "vegetarisches Hack (wahlweise vegan)" is never meat, whichever
/// the cook takes, so the weaker word stays and only the stronger one goes.
/// </summary>
internal static partial class OfferedFreeWords
{
    /// <summary>
    /// The words a stronger one includes. "vegan oder evtl. laktosefrei" is left out on purpose: the
    /// lactose-free pick is made of milk, so the plain food is rated and its swaps are offered.
    /// </summary>
    private static readonly Dictionary<string, string[]> Includes = new(StringComparer.Ordinal)
    {
        ["vegan"] = ["pflanzlich", "vegetarisch", "eifrei"],
        ["pflanzlich"] = ["vegetarisch", "eifrei"],
    };

    private static readonly Dictionary<string, string> SameWord = new(StringComparer.Ordinal)
    {
        ["veggie"] = "vegetarisch",
        ["lactosefrei"] = "laktosefrei",
        ["fructosefrei"] = "fruktosefrei",
    };

    private static List<string> SharedBy(Match choice)
    {
        if (choice.Groups["not"].Success)
        {
            return [];
        }

        var (first, second) = (choice.Groups["words"].Value, choice.Groups["free"].Value);
        var (firstStems, secondStems) = (PromisesIn(first), PromisesIn(second));
        var firstIsList = first.Contains(',', StringComparison.Ordinal) && !choice.Groups["bare"].Success;
        var shared = firstStems.Concat(secondStems).Distinct(StringComparer.Ordinal)
            .Where(s => Promise(firstStems, s, firstIsList || EitherRegex().IsMatch(first))
                && Promise(secondStems, s, second.Contains(',', StringComparison.Ordinal) || EitherRegex().IsMatch(second)))
            .ToList();
        return [.. shared.Where(s => !shared.Exists(other => other != s && IsIncludedIn(other, s)))];
    }

    /// <summary>"vegan und glutenfrei" promises both, "vegan/glutenfrei" only what each of them does.</summary>
    private static bool Promise(List<string> stems, string word, bool eitherOf) =>
        eitherOf ? stems.TrueForAll(s => IsIncludedIn(s, word)) : stems.Exists(s => IsIncludedIn(s, word));

    private static bool IsIncludedIn(string stronger, string word) =>
        stronger == word || (Includes.TryGetValue(stronger, out var included) && included.Contains(word));

    private static List<string> PromisesIn(string words) => [.. FreeStems(words).Select(s => SameWord.GetValueOrDefault(s, s))];

    /// <summary>An offer in front of the first word stays, so it is judged like any other: "Hack (evtl. vegetarisch oder ggf. vegan)" is meat.</summary>
    private static string BeforeTheWords(Match choice) =>
        choice.Groups["first"].Value[..(choice.Groups["words"].Index - choice.Groups["first"].Index)];

    /// <summary>As the first word is written, so "Veggie Hack" keeps its name and "veganes Hack" becomes "vegetarisches Hack".</summary>
    private static string Written(List<string> shared, Match choice)
    {
        var first = FreeWordRegex().Matches(choice.Groups["words"].Value).Select(m => m.Value).ToList();
        return string.Join(" und ", shared.Select(s =>
            first.Find(w => PromisesIn(w).Contains(s)) ?? s + EndingOf(first[^1])));
    }

    /// <summary>
    /// The words a choice in this line weakens, with the word that stays. Only where the line says the word
    /// once: a second "vegan" may belong to another food.
    /// </summary>
    private static Dictionary<string, string> WeakerIn(string rawText)
    {
        var said = FreeStems(rawText).ToList();
        var weaker = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match choice in OfferedChoiceRegex().Matches(SharedFirstPartRegex().Replace(rawText, WithItsOwnEnd)))
        {
            foreach (var word in FreeStems(choice.Value).Where(w => said.Count(s => s == w) == 1))
            {
                if (SharedBy(choice).Find(s => s != word && IsIncludedIn(SameWord.GetValueOrDefault(word, word), s)) is { } kept)
                {
                    weaker[word] = kept;
                }
            }
        }

        return weaker;
    }

    private static string EndingOf(string freeWord) => EndingRegex().Match(freeWord).Value;

    [GeneratedRegex(@"/|(?<!\p{L})(?:oder|bzw)(?!\p{L})", Options)]
    private static partial Regex EitherRegex();
}
