using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap leaves in a line that names two foods, one of them grain ("panierter Seitan", "Zwiebelkuchen").</summary>
public sealed partial class KnowledgeBase
{
    private const FoodTraits GrainTraits = FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans;

    /// <summary>
    /// A bake or a coating is one part of the line, a food inside it the other, and a gluten-free swap
    /// changes only its own part. The rest keeps what it brings or may bring itself: "Panierter
    /// <b>Seitan</b>" is wheat gluten without its breading too, and millet for the couscous leaves the
    /// breading of "Couscous-<b>Nuggets</b>". A word for the same dough ("<b>Dinkel</b>kuchen") or the
    /// same breading is no other part, nor is what the line is for (<see cref="GrainRole"/>).
    /// </summary>
    private static TraitAlternative FixesOwnPart(TraitEntry source, TraitAlternative swap, TraitMatch line)
    {
        if (!swap.FixesTraits.HasFlag(FoodTraits.Gluten))
        {
            return swap;
        }

        bool IsAnother(TraitEntry entry)
        {
            return !entry.Grain.HasFlag(GrainRole.Purpose) && entry.Alternatives.All(a => a.ToDisplay != swap.ToDisplay);
        }

        var others = line.EntriesInLine.Where(IsAnother).ToList();
        var rest = others.Where(e => IsOtherPart(e, source, line))
            .Aggregate(FoodTraits.None, (all, e) => all | e.Contains | e.MayContain);
        if (source.Bake)
        {
            // Also a breaded product: a vegan cordon bleu may hold wheat protein under its breading.
            rest = line.PlantMays.Where(p => IsAnother(p.Entry)).Aggregate(rest, (all, p) => all | p.May);
        }

        return swap with
        {
            FixesTraits = swap.FixesTraits & ~(rest & GrainTraits),
            KeptPollen = PollenOf(source).Contains == FoodTraits.None
                ? others.Select(PollenOf).Aggregate(FoodTraits.None, (all, p) => all | p.Contains | p.May)
                : FoodTraits.None,
        };
    }

    /// <summary>
    /// A swap takes the nickel of its own food only: rice for the millet leaves the chickpeas of "Hirse und
    /// <b>Kichererbsen</b>". A word with the same swap ("<b>Zartbitter</b>schokolade") is no other food.
    /// </summary>
    private static TraitAlternative LeavingOtherNickel(TraitEntry source, TraitAlternative swap, TraitMatch line) =>
        swap.FixesTraits.HasFlag(FoodTraits.Nickel)
            && line.EntriesInLine.Any(e => e.Key != source.Key && e.Contains.HasFlag(FoodTraits.Nickel)
                && !e.Grain.HasFlag(GrainRole.Purpose) && e.Alternatives.All(a => a.ToDisplay != swap.ToDisplay))
            ? swap with { FixesTraits = swap.FixesTraits & ~FoodTraits.Nickel }
            : swap;

    private static bool IsOtherPart(TraitEntry entry, TraitEntry source, TraitMatch line) => source switch
    {
        { Coating: true } => !entry.Grain.HasFlag(GrainRole.Breading),
        { Bake: true } => !entry.Grain.HasFlag(GrainRole.Dough),
        // Crumbs are the breading of "panierte Nudeln mit Paniermehl", not its pasta. Without a coating the
        // other words mostly describe the flour ("Mehl mit Backpulver", "Brösel aus altem Brot").
        { Grain: GrainRole.Flour } when line.Entries.Any(e => e.Coating) =>
            entry.Bake ? !entry.Coating : entry.Grain == GrainRole.None && entry.Contains.HasFlag(FoodTraits.Gluten),
        _ => entry.Bake,
    };

    private static (FoodTraits Contains, FoodTraits May) PollenOf(TraitEntry entry)
    {
        var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
        return (contains & PollenKinds.All, may & PollenKinds.All);
    }

    /// <summary>
    /// Fructans come from the grain or from a food like onion, and a swap changes only one of the two:
    /// a gluten-free one the grain ("<b>Zwiebel</b>brot" keeps its onion), any other one the food
    /// ("<b>panierte</b> Zwiebelringe" keep their breading, unless the line calls it gluten-free).
    /// It does not solve fructans the other side of the line still brings.
    /// </summary>
    private static Substitution WithFructansOfTheOtherSide(Substitution swap, TraitMatch line)
    {
        if (swap.LabelCheck || swap.Fixes is not { } fixes || !fixes.Traits.HasFlag(FoodTraits.Fructans))
        {
            return swap;
        }

        var changesGrain = fixes.Traits.HasFlag(FoodTraits.Gluten);
        var otherSideHasFructans = (changesGrain || line.Contains.HasFlag(FoodTraits.Gluten))
            && line.EntriesInLine.Any(e => !e.Grain.HasFlag(GrainRole.Purpose)
                && e.Contains.HasFlag(FoodTraits.Fructans) && e.Contains.HasFlag(FoodTraits.Gluten) != changesGrain);
        return otherSideHasFructans
            ? swap with { Fixes = fixes with { Traits = fixes.Traits & ~FoodTraits.Fructans } }
            : swap;
    }
}
