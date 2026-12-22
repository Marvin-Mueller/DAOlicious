using DAOlicious.Domain;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>The flags the gold set judges (<see cref="AccuracyGoldTests"/>).</summary>
internal static class AccuracyLabels
{
    /// <summary>Flag label for any lactose load (low or high) and for a histamine class other than well tolerated.</summary>
    public const string Lactose = "Lactose";

    public const string Histamine = "Histamine";

    /// <summary>
    /// The traits the set judges: the EU allergens, diets, legumes, nightshades and pine nuts,
    /// where sources agree on which food has them. FODMAP groups, salicylates, nickel, pollen
    /// kinds and the single tree nuts depend on amounts or on lists that disagree, so a hand
    /// check would only repeat the knowledge base.
    /// </summary>
    public static readonly FoodTraits[] JudgedTraits =
    [
        FoodTraits.Gluten, FoodTraits.Crustaceans, FoodTraits.Egg, FoodTraits.Fish, FoodTraits.Peanut,
        FoodTraits.Soy, FoodTraits.Milk, FoodTraits.TreeNuts, FoodTraits.Celery, FoodTraits.Mustard,
        FoodTraits.Sesame, FoodTraits.Sulphites, FoodTraits.Lupin, FoodTraits.Molluscs, FoodTraits.Meat,
        FoodTraits.Pork, FoodTraits.MammalMeat, FoodTraits.Honey, FoodTraits.Alcohol, FoodTraits.Legumes,
        FoodTraits.Nightshades, FoodTraits.PineNuts,
    ];

    public static readonly string[] All = [.. JudgedTraits.Select(t => t.ToString()), Lactose, Histamine];

    /// <summary>Single nuts count as nuts, soy, peanut and lupin as legumes, pork as mammal meat and meat.</summary>
    public static FoodTraits Families(FoodTraits traits)
    {
        if ((traits & TreeNutKinds.All) != FoodTraits.None)
        {
            traits |= FoodTraits.TreeNuts;
        }

        if ((traits & (FoodTraits.Soy | FoodTraits.Peanut | FoodTraits.Lupin)) != FoodTraits.None)
        {
            traits |= FoodTraits.Legumes;
        }

        if (traits.HasFlag(FoodTraits.Pork))
        {
            traits |= FoodTraits.MammalMeat;
        }

        if (traits.HasFlag(FoodTraits.MammalMeat))
        {
            traits |= FoodTraits.Meat;
        }

        return traits;
    }
}
