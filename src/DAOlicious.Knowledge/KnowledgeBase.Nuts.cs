using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

public sealed partial class KnowledgeBase
{
    /// <summary>The rating of a name without an entry of its own, by the nut, the plant or the last word in it.</summary>
    private HistamineProfile? HistamineOfPart(string name, FoodTraits contains) =>
        NutForms.NutBeforePurpose(name) is { } bought
            ? LookupOne(bought, bought).Histamine
            : (NutForms.RatedName(name) is { } nut ? HistamineOfNut(nut) : null)
                ?? HistamineOfNutBeforeFood(name)
                ?? (PlantCreams.IsLastWord(name, out var plant)
                    ? sighi.HistamineOfPlantCream(plant)
                    : HistamineOfPowderOrHead(name, contains));

    /// <summary>
    /// A food with a nut shape in front ("walnusskern-nudeln"): the worst of both. The
    /// lookup by the last word would see only the food. null when one of them is not rated.
    /// </summary>
    private HistamineProfile? HistamineOfNutBeforeFood(string name) =>
        NutForms.BeforeFood(name) is { } parts
            && HistamineOfNut(parts.Nut) is { } nut
            && LookupOne(parts.Food, parts.Food).Histamine is { } food
                ? WorstWithNut([nut, food])
                : null;

    /// <summary>
    /// A food and the nut behind its "ohne" ("eis ohne milch walnuss"): the class of the stricter one with
    /// the mechanisms of both. When one is not rated, a well tolerated other one would hide
    /// that, so only its warning stays.
    /// </summary>
    private HistamineProfile? HistamineOfBoth(string food, string nut)
    {
        HistamineProfile?[] both = [LookupOne(nut, nut).Histamine, LookupOne(food, food).Histamine];
        var rated = both.OfType<HistamineProfile>().ToList();
        return rated.Count == 0 || (rated.Count < both.Length && rated[0].Class == ToleranceClass.WellTolerated)
            ? null
            : WorstWithNut(rated);
    }

    /// <summary>
    /// A food and what comes with it ("tomate ohne haut mit reis"): the stricter of the two, because the name
    /// as a whole is rated by its last word only. An unknown one leaves the rating open unless the other warns.
    /// For "mit oder ohne" an unknown addition changes nothing, since the plain food is on the table too.
    /// </summary>
    private HistamineProfile? HistamineWithAdded(HistamineProfile? whole, (string Food, string Added, bool Optional) parts)
    {
        var food = LookupOne(parts.Food, parts.Food).Histamine;
        var added = LookupOne(parts.Added, parts.Added).Histamine;
        var rated = (parts.Optional ? new[] { food, added } : [whole, food, added]).OfType<HistamineProfile>().ToList();
        var isOpen = food is null || (!parts.Optional && whole is null && added is null);
        return rated.Count == 0 || (isOpen && rated.All(h => h.Class == ToleranceClass.WellTolerated)) ? null : WorstWithNut(rated);
    }

    /// <summary>
    /// The strictest class with the mechanisms of all foods. Buying fresh helps only when it helps every
    /// food of that class: fresh meat makes the almonds on it no better.
    /// </summary>
    private static HistamineProfile WorstWithNut(IReadOnlyList<HistamineProfile> foods)
    {
        var worst = Worst(foods);
        return worst with { FreshnessDependent = foods.Where(h => h.Class == worst.Class).All(h => h.FreshnessDependent) };
    }

    /// <summary>
    /// The rating of a nut, or the worst one of the nut and the food it is in ("mortadella mit
    /// pistazie"). When nobody rated that food, a well tolerated nut would hide that the rest is
    /// unknown; the warning of any other nut stays.
    /// </summary>
    private HistamineProfile? HistamineOfNut(string name)
    {
        var nut = HistamineOfListed(name) ?? (NutForms.NutItself(name) is { } itself ? HistamineOfListed(itself) : null);
        if (nut is null)
        {
            return null;
        }

        var foods = FoodsInFront(name);
        var rated = foods.OfType<HistamineProfile>().ToList();
        return rated.Count < foods.Count && nut.Class == ToleranceClass.WellTolerated
            ? null
            : WorstWithNut([.. rated, nut]);
    }

    private HistamineProfile? HistamineOfListed(string name) =>
        sighi.HistamineOf(name)
            ?? sighi.HistamineOfAlias(name)
            ?? sighi.HistamineOfCompoundHead(name)
            ?? sighi.HistamineOfCommonName(name);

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
