using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Meat, fish, seafood and tofu bought in a marinade ("mariniertes Schweinssteak"): what the marinade holds
/// depends on the product, and the line names none of it (source MAR in docs/knowledge-base/sources.md).
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>Written behind a line whose marinade the recipe makes itself (<see cref="OwnMarinade"/>).</summary>
    internal const string OwnMarinadeNote = "selbst mariniert";

    /// <summary>The same as for a sauce or marinade named after a dish ("Spareribs-Marinade") in traits.json.</summary>
    private const FoodTraits MarinadeMay = FoodTraits.Mustard | FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Gluten
        | FoodTraits.Wheat | FoodTraits.Nightshades | FoodTraits.Sulphites;

    /// <summary>What an animal food sold in a marinade holds.</summary>
    public const FoodTraits SoldMarinated = FoodTraits.Meat | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Whether a line says that its food comes in a marinade, whoever made it.</summary>
    internal static bool IsMarinated(string text) => MarinatedRegex().IsMatch(Fold(text));

    /// <summary>The note <see cref="OwnMarinade"/> wrote behind a line; empty when there is none.</summary>
    internal static string OwnMarinadeIn(string? rawText) =>
        rawText?.EndsWith($"({OwnMarinadeNote})", StringComparison.Ordinal) == true ? $" ({OwnMarinadeNote})" : string.Empty;

    /// <summary>Whether the food itself is sold in a marinade; bread next to it is not.</summary>
    internal static bool IsSoldMarinated(TraitEntry entry) => entry.Protein || HoldsAnimal(entry);

    private static bool HoldsAnimal(TraitEntry entry) => (entry.Contains & SoldMarinated) != FoodTraits.None;

    /// <summary>
    /// The marinade goes with its food, so that "glutenfreie Nudeln mit marinierter Pouletbrust" keeps the
    /// gluten of the marinade, "veganes Schnitzel, mariniert" loses the fish and "Pouletbrust mit marinierten
    /// Oliven" gets none of it.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithMarinade(List<(TraitEntry Entry, int End)> found, string text, int lineStart, List<int> segments)
    {
        if (!MarinatedRegex().IsMatch(text) || OwnMarinadeRegex().IsMatch(text))
        {
            return found;
        }

        // The species rules compare entries by reference, so one food named twice stays one entry.
        var marinated = found.Where(f => IsSoldMarinated(f.Entry) && IsMarinatedHere(f, text, lineStart, segments)).Select(f => f.Entry)
            .Distinct<TraitEntry>(ReferenceEqualityComparer.Instance)
            .ToDictionary<TraitEntry, TraitEntry, TraitEntry>(e => e, InMarinade, ReferenceEqualityComparer.Instance);
        return found.ConvertAll(f => (marinated.GetValueOrDefault(f.Entry, f.Entry), f.End));
    }

    /// <summary>Anchovies are in some marinades, but nobody marinates tofu in them.</summary>
    private static TraitEntry InMarinade(TraitEntry entry)
    {
        var may = HoldsAnimal(entry) ? MarinadeMay | FoodTraits.Fish : MarinadeMay;
        return entry with { MayContain = entry.MayContain | (may & ~entry.Contains), Marinade = may };
    }

    /// <summary>
    /// "marinierte" is said of the food right behind it, "mariniert" and "in Marinade" of those in front. A word that
    /// stands alone in its part ("Pouletbrust, marinierte", "marinierte und gewürzte Pouletbrust") may mean any
    /// food of the name or the line.
    /// </summary>
    private static bool IsMarinatedHere((TraitEntry Entry, int End) food, string text, int lineStart, List<int> segments)
    {
        return MarinatedRegex().Matches(text).Any(IsSaidOfIt);

        bool IsSaidOfIt(Match word)
        {
            var end = word.Index + word.Length;
            if ((word.Index < lineStart) != (food.End <= lineStart))
            {
                return false;
            }

            var partEnd = segments.Where(s => s >= end).Append(text.Length).Min();
            if (BetweenFoodsInTextRegex().Match(text, end, partEnd - end) is { Success: true } joiner)
            {
                partEnd = joiner.Index;
            }

            var isAlone = string.IsNullOrWhiteSpace(text[end..partEnd]);
            return word.Groups["inflected"].Success
                ? isAlone || (food.End > end && food.End <= partEnd)
                : food.End <= word.Index || (food.End > end && food.End <= partEnd);
        }
    }

    /// <summary>"mariniert", "vormariniertes", "in Kräutermarinade"; not "unmariniert", "nicht mariniert" or "zum Marinieren".</summary>
    [GeneratedRegex(@"(?<![a-z])(?<!(?:nicht|un|kein|keine|keinen) )(?!un)[a-z]*mariniert(?<inflected>e[nmrs]?)?(?![a-z])|(?<![a-z])(?:in|mit)(?: [a-z]+){0,2} [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedRegex();

    [GeneratedRegex(@"(?<![a-z])(?:selbst|selber|hausgemacht) mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:selbst ?gemachte|hausgemachte|eigene)[nmrs]? [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OwnMarinadeRegex();

    [GeneratedRegex(@"(?<![a-z])(?:mit|und|oder|in|im|auf|an|zu|zum|zur|fuer|ohne|sowie|plus|samt|nebst|bzw|dazu)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex BetweenFoodsInTextRegex();
}
