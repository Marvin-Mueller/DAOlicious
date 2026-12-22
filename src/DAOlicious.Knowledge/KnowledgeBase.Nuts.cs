using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

public sealed partial class KnowledgeBase
{
    /// <summary>The rating of a name without an entry of its own, by the nut, the plant or the last word in it.</summary>
    private HistamineProfile? HistamineOfPart(string name) =>
        (NutForms.RatedName(name) is { } nut ? HistamineOfNut(nut) : null)
            ?? (PlantCreams.IsLastWord(name, out var plant)
                ? sighi.HistamineOfPlantCream(plant)
                : sighi.HistamineOfCompoundHead(name) ?? sighi.HistamineOfCommonName(name));

    /// <summary>
    /// The rating of a nut, or the worst one of the nut and the food it is in ("mortadella mit
    /// pistazie"). When nobody rated that food, a well tolerated nut would hide that the rest is
    /// unknown; the warning of any other nut stays.
    /// </summary>
    private HistamineProfile? HistamineOfNut(string name)
    {
        var nut = sighi.HistamineOf(name)
            ?? sighi.HistamineOfAlias(name)
            ?? sighi.HistamineOfCompoundHead(name)
            ?? sighi.HistamineOfCommonName(name);
        if (nut is null)
        {
            return null;
        }

        var foods = FoodsInFront(name);
        var rated = foods.OfType<HistamineProfile>().ToList();
        return rated.Count < foods.Count && nut.Class == ToleranceClass.WellTolerated
            ? null
            : Worst([.. rated, nut]);
    }

    /// <summary>
    /// The ratings of the foods in front of a nut; null = a food without one. A word before a hyphen
    /// need not be a food ("rauch-mandel"), but an unknown one may be, so it counts as unrated. A
    /// separate word is mostly an adjective, so it counts only when it is known as a food.
    /// </summary>
    private List<HistamineProfile?> FoodsInFront(string name)
    {
        var foods = NutForms.WordsBefore(name)
            .Select(w => LookupOne(w, w))
            .Where(l => l.Histamine is not null || l.Match.Entries.Any(e => e.States))
            .Select(l => l.Histamine)
            .ToList();
        if (NutForms.FoodBeforeWith(name) is { } food)
        {
            foods.Add(LookupOne(food, food).Histamine);
        }

        if (NutForms.WordBeforeHyphen(name) is { } word)
        {
            foods.Add(LookupOne(word, word).Histamine);
        }

        return foods;
    }
}
