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

    private const FoodTraits SoldMarinated = FoodTraits.Meat | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Whether a line says that its food comes in a marinade, whoever made it.</summary>
    internal static bool IsMarinated(string text) => MarinatedRegex().IsMatch(Fold(text));

    /// <summary>Whether the food itself is sold in a marinade; bread next to it is not.</summary>
    internal static bool IsSoldMarinated(TraitEntry entry) => entry.Protein || HoldsAnimal(entry);

    private static bool HoldsAnimal(TraitEntry entry) => (entry.Contains & SoldMarinated) != FoodTraits.None;

    /// <summary>
    /// What a bought marinade may add to a food; none for a line without one. Anchovies are in some, but nobody
    /// marinates tofu in them.
    /// </summary>
    internal static FoodTraits MayOfMarinade(IReadOnlyList<TraitEntry> foods, string text)
    {
        var folded = Fold(text);
        var isBought = MarinatedRegex().IsMatch(folded) && !OwnMarinadeRegex().IsMatch(folded) && foods.Any(IsSoldMarinated);
        var anchovies = foods.Any(HoldsAnimal) ? FoodTraits.Fish : FoodTraits.None;
        return isBought ? MarinadeMay | anchovies : FoodTraits.None;
    }

    /// <summary>
    /// The marinade goes with its food, so that "glutenfreie Nudeln mit marinierter Pouletbrust" keeps the
    /// gluten of the marinade and "veganes Schnitzel, mariniert" loses the fish.
    /// </summary>
    private static List<(TraitEntry Entry, int End)> WithMarinade(List<(TraitEntry Entry, int End)> found, string text)
    {
        if (MayOfMarinade([.. found.Select(f => f.Entry)], text) == FoodTraits.None)
        {
            return found;
        }

        // The species rules compare entries by reference, so one food named twice stays one entry.
        var marinated = found.Select(f => f.Entry).Distinct<TraitEntry>(ReferenceEqualityComparer.Instance)
            .ToDictionary<TraitEntry, TraitEntry, TraitEntry>(e => e, e => e with { MayContain = e.MayContain | (MayOfMarinade([e], text) & ~e.Contains) }, ReferenceEqualityComparer.Instance);
        return found.ConvertAll(f => (marinated[f.Entry], f.End));
    }

    /// <summary>"mariniert", "vormariniertes", "in Kräutermarinade"; not "unmariniert", "nicht mariniert" or "zum Marinieren".</summary>
    [GeneratedRegex(@"(?<![a-z])(?<!(?:nicht|un|kein|keine|keinen) )(?!un)[a-z]*mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:in|mit)(?: [a-z]+){0,2} [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedRegex();

    [GeneratedRegex(@"(?<![a-z])(?:selbst|selber|hausgemacht) mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:selbst ?gemachte|hausgemachte|eigene)[nmrs]? [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OwnMarinadeRegex();
}
