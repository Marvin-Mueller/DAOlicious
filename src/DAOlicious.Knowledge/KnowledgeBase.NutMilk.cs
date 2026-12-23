using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap leaves of the nuts in a line that names a food with milk and nuts in one.</summary>
public sealed partial class KnowledgeBase
{
    private const FoodTraits Nuts = FoodTraits.TreeNuts | TreeNutKinds.All;

    private const FoodTraits MilkWithNuts = FoodTraits.Milk | FoodTraits.TreeNuts;

    /// <summary>
    /// Oat drink for "Pistazienmilch mit <b>Mandeln</b>" takes the milk and the pistachios away, not the almonds,
    /// and pumpkin seeds for the almonds leave the pistachio milk. A food with the same swap is replaced with it,
    /// and a nut the line only offers instead is not cooked (<see cref="OnlyInAlternative"/>).
    /// </summary>
    private Substitution WithNutsOfTheRest(TraitEntry source, Substitution swap, TraitMatch line, string text)
    {
        if (swap.Fixes is not { } fixes || (fixes.Traits & Nuts) == FoodTraits.None)
        {
            return swap;
        }

        var others = line.EntriesInLine
            .Where(e => e.Key != source.Key
                && (source.Contains.HasFlag(MilkWithNuts) || e.Contains.HasFlag(MilkWithNuts))
                && e.Alternatives.All(a => a.ToDisplay != swap.ToDisplay))
            .ToList();
        if (others.Count == 0)
        {
            return swap;
        }

        var offeredInstead = OnlyInAlternative(swap.ToDisplay, swap.FromCanonical, text);
        var rest = others.Where(e => !offeredInstead.Contains(e.Key))
            .Aggregate(FoodTraits.None, (all, e) => all | e.Contains | e.MayContain);
        return swap with { Fixes = fixes with { Traits = fixes.Traits & ~(rest & Nuts) } };
    }
}
