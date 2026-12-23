using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Which questions the rating lists leave open for a line (ADR 0070).</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Which rating lists do not know the line (ADR 0070), the one place that decides it:
    /// two questions, histamine and allergens (with lactose), each answered by its own lists.
    /// Histamine is known by a histamine entry (with alias, fish and compound-head fallbacks),
    /// allergens by a trait entry that states something or a checked allergen-free food; a
    /// checked neutral food answers both. One open question is a gap of its own kind; a line
    /// that answers neither, or has no name, is unknown.
    /// </summary>
    public KnowledgeGap GapOf(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return AlternativesOf(canonicalName) is { } alternatives
            ? KnowledgeGapRule.Combine(alternatives.Select(a => SingleGap(a, a, rawText)))
            : SingleGap(canonicalName, rawText, rawText);
    }

    /// <param name="canonicalName">The food.</param>
    /// <param name="rawText">The text its traits are read from.</param>
    /// <param name="line">The whole recipe line, which may say behind the food how it was changed.</param>
    private KnowledgeGap SingleGap(string canonicalName, string rawText, string line)
    {
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return KnowledgeGap.Unknown;
        }

        canonicalName = additives.Resolve(canonicalName);
        if (neutral.Contains(canonicalName))
        {
            return KnowledgeGap.None;
        }

        // "Salz und Pfeffer": every food of a joined line must be known (JoinedFoods).
        if (Joined(canonicalName) is { Count: > 0 } parts)
        {
            return KnowledgeGapRule.Combine(parts.Select(p => AlternativesOf(p) is { } either
                ? KnowledgeGapRule.Combine(either.Select(a => SingleGap(a, a, line)))
                : SingleGap(p, p, line)).Append(PicklingGap(canonicalName)));
        }

        var (match, histamine, _) = Lookup(canonicalName, rawText);

        // Trait-less entries only guard against a wrong match ("drink", "brotaufstrich"), and a
        // lactose value alone says nothing about allergens: neither counts as checked. Nor does a
        // bake whose filling nobody knows ("Blubberstrudel").
        var allergensChecked = match.Entries.Any(e => e.States && !(e.Bake && match.OpenFilling) && AnswersFor(e, line))
            || (allergenFree.Contains(NutritionalYeasts.Respell(TraitNameOf(canonicalName, rawText)), line) && !SighiProfileRepository.NamesSnackFlavour(TraitMatcher.WithoutExclusions(canonicalName), line));
        return (histamine is not null, allergensChecked) switch
        {
            (true, true) => KnowledgeGap.None,
            (true, false) => KnowledgeGap.Allergens,
            (false, true) => KnowledgeGap.Histamine,
            _ => KnowledgeGap.Unknown,
        };
    }

    /// <summary>
    /// "Zwiebeln in Öl eingelegt" are pickles, and the lists rate the fresh onion: the histamine
    /// stays open, unless the line has the worst class anyway.
    /// </summary>
    private KnowledgeGap PicklingGap(string canonicalName) =>
        FoodInMedium.IsPickled(canonicalName)
            && Lookup(canonicalName, canonicalName).Histamine is { Class: not ToleranceClass.Avoid }
                ? KnowledgeGap.Histamine
                : KnowledgeGap.None;

    /// <summary>
    /// A bare name that only says what may be in it answers for the plain food. "Filet" stops
    /// answering at a drying, pickling or filling word anywhere in the line; a mixture nobody
    /// named ("Gemüse") at any word that is not known to add nothing, because too many ready
    /// products are called that ("im Teigmantel", "in Panade").
    /// </summary>
    private bool AnswersFor(TraitEntry entry, string line) =>
        entry.Mixture ? allergenFree.AddsNothing(line, entry.Key)
        : entry.Mode != TraitMatchMode.Name || entry.Contains != FoodTraits.None || !allergenFree.IsChanged(line);

    /// <inheritdoc />
    public bool LeavesFoodOpen(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return Lookup(canonicalName, rawText).Match.Entries.Any(e =>
            e.Mode == TraitMatchMode.Name && e.Contains == FoodTraits.None && e.MayContain != FoodTraits.None);
    }
}
