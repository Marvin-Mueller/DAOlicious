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

        var joined = JoinedFoods.Parts(canonicalName);
        return joined.Count == 0
            ? FoodAndMedium(canonicalName)
            : [.. joined.SelectMany(p => FoodAndMedium(p) is { Count: > 0 } foods ? foods : [p])];
    }

    /// <summary>
    /// A fish the list rates by how it is kept in the medium ("Hering in Essig", "Lachs in der Dose")
    /// stays one food: its fresh entry does not count for it. A fish whose own name says how it is
    /// kept ("Fischstäbchen in Tomatensauce") keeps that entry next to its medium.
    /// </summary>
    private IReadOnlyList<string> FoodAndMedium(string name) =>
        IsKnownWhole(name)
            || FoodInMedium.Parts(name) is not { Count: > 0 } foods
            || (KeptFish(name) is { } kept && kept != KeptFish(foods[0]))
                ? []
                : foods;

    private HistamineProfile? KeptFish(string name) =>
        sighi.HistamineOfPreservedFish(name) is { } kept && traits.Match(name).Contains.HasFlag(FoodTraits.Fish) ? kept : null;

    /// <param name="Name">The food as the canonical name spells it.</param>
    /// <param name="Text">The name and what the line says of it ("nudeln (glutenfrei)").</param>
    private sealed record LineFood(string Name, string Text);

    /// <summary>The foods of the parts of a line that say what they lie in; none for a line without "in".</summary>
    private List<LineFood> FoodsInMedium(string canonicalName, string? rawText)
    {
        if (IsKnownWhole(canonicalName))
        {
            return [];
        }

        var joined = JoinedFoods.Parts(canonicalName);
        List<string> foods = [.. (joined.Count == 0 ? [canonicalName] : joined).SelectMany(FoodAndMedium)];
        if (foods.Count == 0)
        {
            return [];
        }

        var said = FoodInMedium.SaidOfTheFood(canonicalName);
        return [.. foods.Zip(FoodNotes.Of(canonicalName, rawText, foods), (f, note) => new LineFood(f, f + said + note))];
    }

    /// <summary>
    /// The traits of the whole line and of every food in it that lies in something. Entries that
    /// hold for a bare name only ("Köhler", "Gemüse") do not see such a food from the whole line,
    /// but the food counts as checked by them (<see cref="SingleGap"/>). Each food is read by its own
    /// name, so "vegan" in front of the sauce does not clear the schnitzel, together with what the
    /// line says of it (<see cref="FoodNotes"/>).
    /// </summary>
    private TraitMatch WithFoodsInMedium(TraitMatch whole, List<LineFood> foods)
    {
        foreach (var food in foods.Select(f => traits.Match(f.Name, f.Text)))
        {
            var contains = whole.Contains | food.Contains;
            var (all, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(
                contains, (whole.MayContain | food.MayContain) & ~contains));
            whole = whole with
            {
                Contains = all,
                MayContain = may,
                Entries = [.. whole.Entries.Union(food.Entries)],
                EntriesInLine = [.. whole.EntriesInLine.Union(food.EntriesInLine)],
            };
        }

        return whole;
    }

    /// <summary>
    /// A swap of one food does not settle what another food of the line brings: without the salami
    /// the wine of "Salami in Rotwein" is still there. Null when nothing is left that it settles.
    /// </summary>
    private Substitution? SettlingOnlyItsFood(Substitution swap, List<LineFood> foods, Func<string, bool> isItsFood)
    {
        if (swap.Fixes is not { } fixes)
        {
            return swap;
        }

        var others = foods.Where(f => !isItsFood(f.Name) && !FoodInMedium.IsCutOfTheFood(f.Name))
            .Select(f => SingleProfile(f.Name, f.Text)?.ToLoad()).OfType<IngredientLoad>().ToList();
        var left = fixes with
        {
            Histamine = fixes.Histamine && others.All(o => o.Histamine == ToleranceClass.WellTolerated),
            Lactose = fixes.Lactose && others.All(o => o.Lactose == LactoseLoad.None),
            Traits = others.Aggregate(fixes.Traits, (t, o) => t & ~(o.Contains | o.MayContain)),
        };
        return left == fixes || left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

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
