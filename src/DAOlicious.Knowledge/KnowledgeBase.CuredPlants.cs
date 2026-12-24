using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of vegetables and tofu cured like salmon (<see cref="PlantGravlax"/>).</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Nobody has rated what the plant is cured with, and there may be fish in it. So the name with the plant
    /// alone can only warn ("Tofu", "eingelegte Auberginen"), never say that all of it is well tolerated.
    /// </summary>
    private HistamineProfile? HistamineOfCuredPlant(string plain, FoodTraits contains) =>
        HistamineOfName(plain, contains) is { Class: not ToleranceClass.WellTolerated } warning ? warning : null;
}
