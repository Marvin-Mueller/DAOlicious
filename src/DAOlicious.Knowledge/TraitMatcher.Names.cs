using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Entries that hold only for the name of the ingredient itself (<see cref="TraitMatchMode.Name"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The word an ingredient is named by and where it starts in the folded canonical name: the
    /// whole name, or its last word after adjectives ("gepökelte zunge" → "zunge"). The histamine
    /// list knows such names by their last word too, so without this the food would count as
    /// known and its traits would be missing.
    /// </summary>
    private static (string Name, int Start) NameHead(string canonical, string raw)
    {
        var name = Fold(canonical);
        var described = WithoutTradeWords(name);
        var head = NutritionKnowledge.AdjectiveHead(described) ?? described;
        return head == name || IsWildPlant(raw, head) ? (name, 0) : (head, name.Length - head.Length);
    }

    /// <summary>"tk wild", "bio filet": short words in front that say how the food is sold, not what it is.</summary>
    private static string WithoutTradeWords(string name)
    {
        foreach (var word in TradeWords)
        {
            if (name.StartsWith(word, StringComparison.Ordinal))
            {
                return name[word.Length..];
            }
        }

        return name;
    }

    /// <summary>
    /// "Kräuter wild": the plant in front has an adjective's ending, but it is the noun and "wild"
    /// the adjective. Told by the capitals; "Frisches wild" with its neuter ending is still game.
    /// </summary>
    private static bool IsWildPlant(string raw, string head) => head == "wild" && WildPlantRegex().IsMatch(raw);

    /// <summary>
    /// A bare cut that may be meat or fish ("Filet") says nothing more once the animal stands right
    /// behind it: "Filet (Rind)" is no fish, "Filets (Lachs)" no meat. Only right behind it: "Filet
    /// in Fischfond" leaves the animal open.
    /// </summary>
    private static bool IsSettledCut(TraitEntry entry, List<(TraitEntry Entry, int End)> found, string text)
    {
        const FoodTraits either = FoodTraits.Meat | FoodTraits.Fish;
        return entry.Mode == TraitMatchMode.Name
            && (entry.MayContain & either) == either
            && found.Any(f => f.Entry != entry
                && (f.Entry.Species || (f.Entry.Contains & (FoodTraits.Pork | FoodTraits.Fish)) != FoodTraits.None)
                && CutLinkWords.Any(link => text[..(f.End - f.Entry.Key.Length)].EndsWith($" {entry.Key} {link}", StringComparison.Ordinal)));
    }

    private static readonly string[] TradeWords = ["tk ", "bio "];

    /// <summary>What may stand between a cut and its animal ("Filet <b>vom</b> Rind").</summary>
    private static readonly string[] CutLinkWords = ["", "vom ", "von "];

    [GeneratedRegex(@"(?<!\p{L})\p{Lu}\p{Ll}*(?<!es) wild(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex WildPlantRegex();
}
