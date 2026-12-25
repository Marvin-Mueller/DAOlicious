using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Dairy with a flavour: "Bananenmilch" and "Erdbeerjoghurt" are still sold without lactose.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// What a fruit, a spice or honey brings. Plants that drinks and yoghurts are made of bring something else
    /// (gluten, soy, nuts, nickel, the nightshades of the potato), so "Haferjoghurt" names no flavour.
    /// </summary>
    private const FoodTraits FlavourTraits = FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.Fructans
        | FoodTraits.Salicylates | FoodTraits.LatexFruits | FoodTraits.LtpFoods | FoodTraits.Honey | PollenKinds.All;

    private static bool HasOnlyFlavoursBesideHead(TraitMatch name) =>
        name.Entries.All(e => name.HeadEntries.Contains(e)
            || (e.Lactose is null && (TraitsOf(e) & ~FlavourTraits) == FoodTraits.None));

    /// <summary>
    /// The swap when it only takes the lactose out of the same food, so the flavour keeps all it brings, its pollen
    /// kinds too; null for any other, as a plant drink would be another food.
    /// </summary>
    private static Substitution? WithoutLactoseOnly(Substitution swap, TraitMatch name) =>
        swap.Fixes is { Lactose: true, Histamine: false, Traits: FoodTraits.None } fixes
            ? swap with { Fixes = fixes with { KeptPollen = fixes.KeptPollen | ((name.Contains | name.MayContain) & PollenKinds.All) } }
            : null;
}
