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

        var rest = line.Entries
            .Where(e => !e.Grain.HasFlag(GrainRole.Purpose) && IsOtherPart(e, source)
                && e.Alternatives.All(a => a.ToDisplay != swap.ToDisplay))
            .Aggregate(FoodTraits.None, (all, e) => all | e.Contains | e.MayContain);
        return swap with { FixesTraits = swap.FixesTraits & ~(rest & GrainTraits) };
    }

    private static bool IsOtherPart(TraitEntry entry, TraitEntry source) => source switch
    {
        { Coating: true } => !entry.Grain.HasFlag(GrainRole.Breading),
        { Bake: true } => !entry.Grain.HasFlag(GrainRole.Dough),
        // Flour and crumbs belong to any dough or breading, but not to the pasta next to them.
        { Grain: GrainRole.Flour } => entry.Grain is GrainRole.None or GrainRole.Whole,
        _ => entry.Bake,
    };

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
            && line.Entries.Any(e => !e.Grain.HasFlag(GrainRole.Purpose)
                && e.Contains.HasFlag(FoodTraits.Fructans) && e.Contains.HasFlag(FoodTraits.Gluten) != changesGrain);
        return otherSideHasFructans
            ? swap with { Fixes = fixes with { Traits = fixes.Traits & ~FoodTraits.Fructans } }
            : swap;
    }
}
