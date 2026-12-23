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
            return [.. substitutions.FindAll(pickled, context), .. inherited.Select(KeepingHistamine).OfType<Substitution>()];
        }

        // "Paprika und eingelegte Zwiebeln": the caller drops the swap where the other food is a problem too.
        var ofParts = JoinedFoods.Parts(canonicalName).Select(PickledVegetables.SwapKey).OfType<string>().Distinct(StringComparer.Ordinal);
        return [.. ofParts.SelectMany(key => substitutions.FindAll(key, context)), .. inherited];
    }

    /// <summary>
    /// The swap takes the pickle away, not what else the line has and its name leaves out ("Paprika, eingelegt in
    /// Essig gefüllt mit Thunfisch"), so with such a word in it no swap settles the histamine of the line.
    /// </summary>
    /// <remarks>Another vinegar never settles it where a vegetable was pickled: the list rates it by the pickling.</remarks>
    private IReadOnlyList<Substitution> KeepingHistamineBesidePickle(
        IReadOnlyList<Substitution> swaps, string canonicalName, string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText) || !swaps.Any(s => s.Fixes?.Histamine is true))
        {
            return swaps;
        }

        var isLaidIn = PickledVegetables.AreLaidIn(rawText);
        var leavesOutFood = PickledVegetables.AreIn(canonicalName, rawText)
            && PickledVegetables.UnreadWords(canonicalName, rawText).Any(MayCarryHistamine);
        return !isLaidIn && !leavesOutFood ? swaps : [.. swaps
            .Select(s => leavesOutFood || s.Fixes?.SubstituteKey == PickledVegetables.OtherVinegar ? KeepingHistamine(s) : s)
            .OfType<Substitution>()];
    }

    private bool MayCarryHistamine(string word) =>
        LookupOne(word, word).Histamine is not { Class: ToleranceClass.WellTolerated };
}
