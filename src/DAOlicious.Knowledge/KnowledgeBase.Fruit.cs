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

    /// <summary>A product word ends the search: "Erdbeeren Marmelade" is no more a berry than "Erdbeermarmelade".</summary>
    private TraitMatch LastFood(string part) =>
        part.Split(' ')
            .Reverse()
            .Select(word => word[(word.LastIndexOf('-', StringComparison.Ordinal) + 1)..])
            .Select(word => FruitProduct().IsMatch(TraitMatcher.Fold(word)) ? null : traits.Match(word))
            .FirstOrDefault(match => match is null || match.Entries.Count > 0) ?? TraitMatch.Empty;

    /// <summary>
    /// The names whose swaps an entry hands on. Unripe papaya is a crisp vegetable, so its swaps are those of
    /// <see cref="GreenPapaya"/>, however the line words it ("geraspelte grüne Papaya", "2 unreife Papayas").
    /// </summary>
    private static IEnumerable<string> SwapKeys(TraitEntry entry, string canonicalName) =>
        entry.Key == "papaya" && UnripePapaya().IsMatch(canonicalName)
            ? [GreenPapaya]
            : new[] { entry.Key, entry.AlternativesOf }.OfType<string>();

    private const string GreenPapaya = "grüne papaya";

    /// <summary>What comes with the fruit: "Mandarinen im eigenen Saft", "Kiwis mit Schale".</summary>
    [GeneratedRegex(@"\s(?:mit|ohne|in|im)\s.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Accompaniment();

    [GeneratedRegex(@"\s(?:und|oder)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Joiner();

    [GeneratedRegex(@"\b(?:saft|schalen?|abrieb|zesten?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex JuiceOrZest();

    /// <summary>Adjectives may stand between the two: "grüne, geraspelte Papaya".</summary>
    [GeneratedRegex(@"\b(?:grün|unreif)(?:e[mnrs]?)?(?:,?\s+\p{L}+e[mnrs]?)*,?\s+(?:\p{L}+-)?papaya", RegexOptions.IgnoreCase)]
    private static partial Regex UnripePapaya();

    [GeneratedRegex("^(?:eis|mus)$|(?:marmelade|konfituere|konfi|gelee|sorbet|glace|sirup|konzentrat|pulver|extrakt|aroma|essig|likoer|kompott|pueree|mousse|sauce|sosse)n?$", RegexOptions.CultureInvariant)]
    private static partial Regex FruitProduct();
}
