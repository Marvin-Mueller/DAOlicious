using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of vegetables and tofu cured like salmon (<see cref="PlantGravlax"/>).</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Nobody has rated what the plant is cured with, and there may be fish in it. So the plant can only warn
    /// ("Tofu-Gravlax"), never say that all of it is well tolerated ("Karotten-Gravlax").
    /// </summary>
    private HistamineProfile? HistamineOfCuredPlant(string plant) =>
        LookupOne(plant, plant).Histamine is { Class: not ToleranceClass.WellTolerated } warning ? warning : null;
}
