using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Meat, fish, seafood and tofu bought in a marinade ("mariniertes Schweinssteak"): what the marinade holds
/// depends on the product, and the line names none of it (source MAR in docs/knowledge-base/sources.md).
/// Steps that marinate the food do not take it back: free text cannot tell for sure that no bought marinade is meant,
/// and a wrong guess would hide an allergen. Only the line itself can say "selbst mariniert".
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>Written behind a line whose marinade is made of the other lines.</summary>
    private const string OwnMarinadeNote = "selbst mariniert";

    /// <summary>The same as for a sauce or marinade named after a dish ("Spareribs-Marinade") in traits.json.</summary>
    private const FoodTraits MarinadeMay = FoodTraits.Mustard | FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Gluten
        | FoodTraits.Wheat | FoodTraits.Nightshades | FoodTraits.Sulphites;

    /// <summary>What an animal food sold in a marinade holds.</summary>
    private const FoodTraits SoldMarinated = FoodTraits.Meat | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Whether a line says that its food comes in a marinade, whoever made it.</summary>
    private static bool IsMarinated(string text) => MarinatedRegex().IsMatch(Fold(text));

    /// <summary>
    /// The line's text, with a note behind it that its marinade is made of the other lines, as on the full ingredient
    /// list of a product.
    /// </summary>
    public static string WithOwnMarinade(string canonicalName, string rawText) =>
        IsMarinated($"{canonicalName} {rawText}") ? $"{rawText} ({OwnMarinadeNote})" : rawText;

    /// <summary>The note <see cref="WithOwnMarinade"/> wrote behind a line; empty when there is none.</summary>
    internal static string OwnMarinadeIn(string? rawText) =>
        rawText?.EndsWith($"({OwnMarinadeNote})", StringComparison.Ordinal) == true ? $" ({OwnMarinadeNote})" : string.Empty;

    /// <summary>Whether the food itself is sold in a marinade; bread next to it is not.</summary>
    private static bool IsSoldMarinated(TraitEntry entry) => entry.Protein || HoldsAnimal(entry);

    /// <summary>Also "Filet" and "Nuggets", which only may be meat.</summary>
    private static bool HoldsAnimal(TraitEntry entry) =>
        ((entry.Contains | entry.MayContain) & SoldMarinated) != FoodTraits.None;

    /// <summary>The "Fischsauce" or "Rinderbouillon" that vegetables lie in is no marinated fish or beef.</summary>
    private static bool IsInSeasoning(int foodEnd, string text)
    {
        var wordEnd = text.AsSpan(foodEnd).IndexOf(' ');
        var word = wordEnd < 0 ? text : text[..(foodEnd + wordEnd)];
        return SeasoningRegex().IsMatch(word.Split(' ')[^1]);
    }

    /// <summary>
    /// The marinade goes with its food, so that "glutenfreie Nudeln mit marinierter Pouletbrust" keeps the
    /// gluten of the marinade, "veganes Schnitzel, mariniert" loses the fish and "Pouletbrust mit marinierten
    /// Oliven" gets none of it.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithMarinade(
        List<(TraitEntry Entry, int End)> found, string text, int lineStart, List<int> segments, List<PreparedSpan> prepared)
    {
        if (!MarinatedRegex().IsMatch(text) || OwnMarinadeRegex().IsMatch(text))
        {
            return found;
        }

        // The species rules compare entries by reference, so one food named twice stays one entry.
        // What a "glutenfrei mariniert" takes from the marinade counts when no other word marinates the food as well.
        var marinated = found.Where(f => IsSoldMarinated(f.Entry) && !IsInSeasoning(f.End, text))
            .SelectMany(f => MarinatedHere(f, found, text, lineStart, segments)
                .Select(word => (f.Entry, prepared.Find(p => p.Holds(word.Index + word.Length - 1)).Free)))
            .GroupBy<(TraitEntry Entry, Freed Free), TraitEntry>(m => m.Entry, ReferenceEqualityComparer.Instance)
            .ToDictionary<IGrouping<TraitEntry, (TraitEntry Entry, Freed Free)>, TraitEntry, TraitEntry>(
                g => g.Key, g => InMarinade(g.Key, g.Select(m => m.Free).Aggregate((all, one) => all.And(one))), ReferenceEqualityComparer.Instance);
        return found.ConvertAll(f => (marinated.GetValueOrDefault(f.Entry, f.Entry), f.End));
    }

    /// <summary>Anchovies are in some marinades, but nobody marinates tofu in them.</summary>
    private static TraitEntry InMarinade(TraitEntry entry, Freed free)
    {
        var may = (HoldsAnimal(entry) ? MarinadeMay | FoodTraits.Fish : MarinadeMay) & ~(free.Removes | free.Along);
        return entry with { MayContain = entry.MayContain | (may & ~entry.Contains), Marinade = may };
    }

    /// <summary>
    /// "marinierte" is said of the food right behind it, "mariniert" and "in Marinade" of those in front. A word that
    /// stands alone in its part or only next to adjectives ("Pouletbrust, marinierte", "marinierte zarte und saftige Pouletbrust") may mean any
    /// food of the name or the line.
    /// </summary>
    private static IEnumerable<Match> MarinatedHere(
        (TraitEntry Entry, int End) food, List<(TraitEntry Entry, int End)> found, string text, int lineStart, List<int> segments)
    {
        return MarinatedRegex().Matches(text).Where(IsSaidOfIt);

        bool IsSaidOfIt(Match word)
        {
            var end = word.Index + word.Length;
            if ((word.Index < lineStart) != (food.End <= lineStart))
            {
                return false;
            }

            var partEnd = segments.Where(s => s >= end).Append(text.Length).Min();
            var joiner = BetweenFoodsInTextRegex().Match(text, end, partEnd - end);
            if (joiner.Success)
            {
                partEnd = joiner.Index;
            }

            var words = text[end..partEnd].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var isAlone = words.Length == 0
                || (joiner.Value == "und" && Array.TrueForAll(words, w => IsAdjectiveWith(word.Groups["inflected"].Value, w))
                    && !found.Exists(f => f.End > end && f.End <= partEnd));
            return word.Groups["inflected"].Success
                ? isAlone || (food.End > end && food.End <= partEnd)
                : food.End <= word.Index || (food.End > end && food.End <= partEnd);
        }
    }

    /// <summary>
    /// "zarte" behind "marinierte": the same ending. "-en" says nothing, it is the plural of "Oliven", too.
    /// </summary>
    private static bool IsAdjectiveWith(string ending, string word) =>
        ending is not ("" or "en") && word.EndsWith(ending, StringComparison.Ordinal);

    /// <summary>"mariniert", "vormariniertes", "in Kräutermarinade", "an Marinade"; not "unmariniert", "nicht mariniert", "nicht in Marinade" or "zum Marinieren".</summary>
    [GeneratedRegex(@"(?<![a-z])(?<!(?:nicht|un|kein|keine|keinen) )(?!un)[a-z]*mariniert(?<inflected>e[nmrs]?)?(?![a-z])|(?<![a-z])(?<!nicht )(?:in|mit|an)(?: [a-z]+){0,2} [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedRegex();

    [GeneratedRegex(@"(?<![a-z])(?:selbst|selber|hausgemacht) mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:selbst ?gemachte|hausgemachte|eigene)[nmrs]? [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OwnMarinadeRegex();

    [GeneratedRegex("(?:bouillon|bruehe|fond|jus|gewuerz|wuerze|sauce|sosse|paste|fett|schmalz|kaviar|rogen|extrakt|pulver)n?$", RegexOptions.CultureInvariant)]
    private static partial Regex SeasoningRegex();

    [GeneratedRegex(@"(?<![a-z])(?:mit|und|oder|in|im|auf|an|zu|zum|zur|fuer|ohne|sowie|plus|samt|nebst|bzw|dazu)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex BetweenFoodsInTextRegex();
}
