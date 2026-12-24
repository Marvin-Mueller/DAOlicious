using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine of powders, pastes and cubes without an entry of their own.</summary>
public sealed partial class KnowledgeBase
{
    private HistamineProfile? HistamineOfPowderOrHead(string canonicalName, FoodTraits contains) =>
        sighi.FoodOfPowder(canonicalName) is { } food
            ? HistamineOfName(food, contains)
            : sighi.HistamineOfCompoundHead(canonicalName) ?? sighi.HistamineOfCommonName(canonicalName);

    /// <summary>
    /// The lookup rates a "Tomaten-Paprika-Paste" by its last food, and the tomato in front may be the stricter one:
    /// the worst of all foods in the name counts. When nobody rated the last food, only the worst class of the others
    /// stands, because a milder one would hide that something is unknown.
    /// </summary>
    private HistamineProfile? WithOtherFoodsOfPowder(string name, HistamineProfile? byLastFood)
    {
        var others = sighi.OtherFoodsOfPowder(name, IsOwnFood).Select(f => LookupOne(f, f).Histamine).OfType<HistamineProfile>().ToList();
        return others.Count == 0 || (byLastFood is null && others.TrueForAll(h => h.Class != ToleranceClass.Avoid))
            ? byLastFood
            : Worst(byLastFood is null ? others : [.. others, byLastFood]);
    }

    /// <summary>The other lists have an entry for the whole word: "Wein-Trauben" are grapes, no wine.</summary>
    private bool IsOwnFood(string word)
    {
        var folded = TraitMatcher.Fold(word);
        return allergenFree.Contains(word)
            || traits.Match(word).Entries.Any(e => folded.StartsWith(e.Key, StringComparison.Ordinal) && folded.Length - e.Key.Length < 3);
    }
}
