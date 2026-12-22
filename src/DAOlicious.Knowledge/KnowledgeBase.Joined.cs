using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Lines that name more than one food: joined by "und" (<see cref="JoinedFoods"/>) or a food and
/// what it lies in (<see cref="FoodInMedium"/>). Every food is rated, the line carries the worst.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// The foods of a joined line ("salz und pfeffer", "tomaten in olivenöl"), or none when the
    /// name is one food or the lists know the whole name (a neutral food or an exact histamine
    /// entry or alias).
    /// </summary>
    private IReadOnlyList<string> Joined(string canonicalName)
    {
        if (IsKnownWhole(canonicalName))
        {
            return [];
        }

        var name = FoodInMedium.WithoutJoinedStates(canonicalName);
        var joined = JoinedFoods.Parts(name);
        return joined.Count == 0
            ? FoodAndMedium(name)
            : [.. joined.SelectMany(p => FoodAndMedium(p) is { Count: > 0 } foods ? foods : [p])];
    }

    /// <summary>
    /// A fish the list rates by how it is kept ("Hering in Essig", "Lachs in der Dose") stays one
    /// food: its fresh entry does not count for it. So does meat ("Rindfleisch getrocknet").
    /// </summary>
    private IReadOnlyList<string> FoodAndMedium(string name)
    {
        if (IsKnownWhole(name)
            || (sighi.HistamineOfPreservedFish(name) is not null && traits.Match(name).Contains.HasFlag(FoodTraits.Fish))
            || HistamineOfKeptMeat(name, traits.Match(name)) is not null)
        {
            return [];
        }

        // "Tomaten aus dem Glas in Öl": the food in front of the medium may name its own pack.
        var parts = FoodInMedium.Parts(name);
        return parts.Count > 0 && FoodAndMedium(parts[0]) is { Count: > 0 } food
            ? [.. food, .. parts.Skip(1)]
            : parts;
    }

    private HistamineProfile? HistamineOfKeptMeat(string name, TraitMatch match) =>
        match.Contains.HasFlag(FoodTraits.Meat) ? sighi.HistamineOfKeptMeat(name) : null;

    private bool IsKnownWhole(string canonicalName) =>
        neutral.Contains(canonicalName)
            || sighi.HistamineOf(canonicalName) is not null
            || sighi.HistamineOfAlias(canonicalName) is not null;

    /// <summary>
    /// The food whose curated swaps fit the line: "Ananas in Wasser" takes the pineapple's. A
    /// medium with a load of its own ("in Rotwein", "in Butter") stays in the pan after the swap,
    /// so such a line keeps its whole name and gets no swap that claims to settle it.
    /// </summary>
    private string FoodToSwap(string canonicalName) =>
        JoinedFoods.Parts(canonicalName).Count == 0
            && Joined(canonicalName) is { Count: > 0 } parts
            && parts.Skip(1).All(IsHarmless)
                ? parts[0]
                : canonicalName;

    private bool IsHarmless(string medium) =>
        SingleGap(medium, medium, medium) == KnowledgeGap.None
            && SingleProfile(medium, medium)?.ToLoad() is null
                or { Histamine: ToleranceClass.WellTolerated, Lactose: LactoseLoad.None };
}
