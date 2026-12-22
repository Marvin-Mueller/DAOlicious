using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Which longer names of a fruit still mean pieces of it: "reife Kiwis" and "Bio-Clementinen" do.
/// "Kiwi-Joghurt" is another food, and juice or zest ("Saft aus 2 Mandarinen", "Abrieb 1
/// Bio-Mandarine") serves another purpose, so a swap for the fruit would be wrong there.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The fruit is the last food of the name or of one part of an "und"/"oder" line. Of a
    /// hyphenated word only the end counts, so a product the knowledge base does not know
    /// ("Mandarinen-Sorbet") is no fruit either.
    /// </summary>
    private bool MeansTheFruit(TraitEntry fruit, string canonicalName)
    {
        var name = Accompaniment().Replace(canonicalName, string.Empty);
        return !JuiceOrZest().IsMatch(name)
            && Joiner().Split(name).Any(part => LastFood(part).HeadEntries.Contains(fruit));
    }

    private TraitMatch LastFood(string part) =>
        part.Split(' ')
            .Reverse()
            .Select(word => traits.Match(word[(word.LastIndexOf('-', StringComparison.Ordinal) + 1)..]))
            .FirstOrDefault(match => match.Entries.Count > 0) ?? TraitMatch.Empty;

    /// <summary>What comes with the fruit: "Mandarinen im eigenen Saft", "Kiwis mit Schale".</summary>
    [GeneratedRegex(@"\s(?:mit|ohne|in|im)\s.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Accompaniment();

    [GeneratedRegex(@"\s(?:und|oder)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Joiner();

    [GeneratedRegex(@"\b(?:saft|schalen?|abrieb|zesten?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex JuiceOrZest();
}
