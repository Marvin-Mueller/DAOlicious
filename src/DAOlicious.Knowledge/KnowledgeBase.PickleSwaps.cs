using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>The swaps of a pickled vegetable, alone or next to other foods.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// A pickled vegetable keeps the inherited swaps for everything but histamine: the list rates it
    /// by the pickling, which another vinegar or oil does not take away.
    /// </summary>
    private IReadOnlyList<Substitution> PickledOrInherited(string canonicalName, CookingContext context, string? rawText)
    {
        var inherited = Inherited(canonicalName, context, rawText);
        if (PickledVegetables.SwapKey(canonicalName) is { } pickled)
        {
            return [.. substitutions.FindAll(pickled, context), .. inherited.Select(WithoutHistamineFix).OfType<Substitution>()];
        }

        // "Paprika und eingelegte Zwiebeln": the caller drops the swap where the other food is a problem too.
        var ofParts = JoinedFoods.Parts(canonicalName).Select(PickledVegetables.SwapKey).OfType<string>().Distinct(StringComparer.Ordinal);
        return [.. ofParts.SelectMany(key => substitutions.FindAll(key, context)), .. inherited];
    }

    private static Substitution? WithoutHistamineFix(Substitution swap) => swap.Fixes switch
    {
        { Histamine: true, Lactose: false, Traits: FoodTraits.None } => null,
        { Histamine: true } fixes => swap with { Fixes = fixes with { Histamine = false } },
        _ => swap,
    };
}
