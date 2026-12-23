using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Swaps on a line with a bought marinade (TraitMatcher.Marinades.cs).</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Gluten-free crumbs or bread leave the marinade of "paniertes mariniertes Schnitzel" as it is, so they do
    /// not settle what it may hold, nor does a swap for the fish sauce next to it. Only a swap for the marinated
    /// food itself takes its marinade away. Null when nothing is left that the swap settles.
    /// </summary>
    private static Substitution? KeepingMarinade(Substitution? swap, TraitEntry source, TraitMatch line)
    {
        var marinade = source.Marinade != FoodTraits.None ? FoodTraits.None : line.Entries.Aggregate(FoodTraits.None, (all, e) => all | e.Marinade);
        if (swap?.Fixes is not { } fixes || (fixes.Traits & marinade) == FoodTraits.None)
        {
            return swap;
        }

        var left = fixes with { Traits = fixes.Traits & ~marinade };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }
}
