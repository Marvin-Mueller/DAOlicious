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

    /// <summary>
    /// What the marinade of the line may hold. Anchovies are in some ("Worcester"), but nobody marinates tofu
    /// for vegans in them.
    /// </summary>
    private static FoodTraits MayOfMarinade(List<(TraitEntry Entry, int End)> found, string text)
    {
        if (!MarinatedRegex().IsMatch(text) || OwnMarinadeRegex().IsMatch(text))
        {
            return FoodTraits.None;
        }

        return found.Exists(f => (f.Entry.Contains & SoldMarinated) != FoodTraits.None) ? MarinadeMay | FoodTraits.Fish
            : found.Exists(f => f.Entry.Protein) ? MarinadeMay
            : FoodTraits.None;
    }

    /// <summary>"mariniert", "vormariniertes", "in Kräutermarinade"; not "unmariniert", "nicht mariniert" or "zum Marinieren".</summary>
    [GeneratedRegex(@"(?<![a-z])(?<!(?:nicht|un|kein|keine|keinen) )(?!un)[a-z]*mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:in|mit)(?: [a-z]+){0,2} [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex MarinatedRegex();

    [GeneratedRegex(@"(?<![a-z])(?:selbst|selber|hausgemacht) mariniert(?:e[nmrs]?)?(?![a-z])|(?<![a-z])(?:selbst ?gemachte|hausgemachte|eigene)[nmrs]? [a-z]*marinade(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex OwnMarinadeRegex();
}
