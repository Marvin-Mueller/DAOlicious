using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Result of matching one ingredient text.</summary>
public sealed record TraitMatch(
    FoodTraits Contains,
    FoodTraits MayContain,
    /// <summary>Lactose load from the matched entries; null when no entry says anything.</summary>
    LactoseLoad? Lactose,
    /// <summary>true = a qualifier like "laktosefrei" or "vegan" removes the lactose.</summary>
    bool LactoseFree,
    IReadOnlyList<TraitEntry> Entries)
{
    /// <summary>
    /// Entries that name the ingredient itself (the head of the compound, "Hafer<b>drink</b>"
    /// → "drink", not "hafer"). Only their alternatives are offered as substitutions.
    /// </summary>
    public IReadOnlyList<TraitEntry> HeadEntries { get; init; } = [];

    /// <summary>
    /// true = a bake whose filling nobody knows ("Blubberstrudel"): its dough is known, the line is
    /// not checked. See TraitMatcher.Fillings.cs.
    /// </summary>
    public bool OpenFilling { get; init; }

    /// <summary>
    /// The entries with what they bring to this line: the noodles of "Strudel ohne Ei mit
    /// glutenfreien Nudeln" have no gluten here, while <see cref="Entries"/> names them as they are.
    /// </summary>
    public IReadOnlyList<TraitEntry> EntriesInLine { get; init; } = Entries;

    /// <summary>What a plant substitute in the line may be made of, per food it stands for ("vegane <b>Schnitzel</b>" may be wheat protein).</summary>
    public IReadOnlyList<(TraitEntry Entry, FoodTraits May)> PlantMays { get; init; } = [];

    /// <summary>
    /// Pollen kinds of the line whose cross-reaction cooking removes (ADR 0071): a kind counts
    /// only when every matched entry that brings it marks it heat labile, so a heat-stable food
    /// in the same line (celery next to apple) keeps it stable. A kind the whole line carries
    /// that no single entry brings (added when the line is put together, e.g. generic nuts
    /// that may be hazelnut) is stable too.
    /// </summary>
    public FoodTraits HeatLabile
    {
        get
        {
            var labile = FoodTraits.None;
            var stable = FoodTraits.None;
            var brought = FoodTraits.None;
            foreach (var entry in Entries.Concat(EntriesInLine))
            {
                var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
                var kinds = (contains | may) & PollenKinds.Kinds;
                brought |= kinds;
                labile |= entry.HeatLabile;
                stable |= kinds & ~entry.HeatLabile;
            }

            // Cooking the apple does nothing for the soy a vegan sausage may be made of.
            stable |= PlantMays.Aggregate(FoodTraits.None, (all, p) => all | p.May) & PollenKinds.Kinds;
            var line = (Contains | MayContain) & PollenKinds.Kinds;
            stable |= line & ~brought;
            return labile & ~stable & line;
        }
    }

    /// <summary>No trait found.</summary>
    public static readonly TraitMatch Empty = new(FoodTraits.None, FoodTraits.None, null, false, []);
}
