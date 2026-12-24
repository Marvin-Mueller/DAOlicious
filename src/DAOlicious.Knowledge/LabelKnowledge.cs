using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The knowledge base for the full ingredient list of a product. A label has to name every EU
/// allergen, also one in a flavouring or in what a yeast grew on (source LBL in
/// docs/knowledge-base/sources.md), and its line is rated by itself: "Aroma (enthält Gerste)" is not
/// silent. So a flavouring or yeast extract without one holds none, and only what a label need not say
/// stays open: meat or alcohol in a flavouring, salicylates in yeast extract. A recipe line
/// ("1 Fläschchen Aroma") has no label to go by and keeps its gap. Ingest only.
/// </summary>
/// <param name="knowledge">The knowledge base, or the one of the product's title.</param>
public sealed partial class LabelKnowledge(IIntoleranceProfileLookup knowledge) : IIntoleranceProfileLookup
{
    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName) => knowledge.LookupProfile(canonicalName);

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName, string rawText) => knowledge.LookupProfile(canonicalName, rawText);

    /// <inheritdoc />
    public string DisplayName(string canonicalName) => knowledge.DisplayName(canonicalName);

    /// <inheritdoc />
    public string DisplayName(string canonicalName, string rawText) => knowledge.DisplayName(canonicalName, rawText);

    /// <inheritdoc />
    public bool LeavesFoodOpen(string canonicalName, string rawText) => knowledge.LeavesFoodOpen(canonicalName, rawText);

    /// <inheritdoc />
    public KnowledgeGap GapOf(string canonicalName, string rawText)
    {
        var gap = knowledge.GapOf(canonicalName, rawText);
        return gap == KnowledgeGap.Allergens ? AllergensOnLabel(rawText) : gap;
    }

    /// <summary>Reads the printed text, not the name: a word the parser dropped may be the allergen.</summary>
    private static KnowledgeGap AllergensOnLabel(string printed) =>
        TraitMatcher.Fold(LactoseFreeRegex().Replace(printed ?? string.Empty, string.Empty)).Trim() switch
        {
            var text when YeastExtractRegex().IsMatch(text) || IsFlavouring(text) => KnowledgeGap.Unlabelled,
            _ => KnowledgeGap.Allergens,
        };

    /// <summary>
    /// A flavouring that names no food, or one that is no allergen ("Vanillearoma"). Any other name
    /// stays unchecked: with "Nougataroma" the label has said enough, but the lists do not know it.
    /// </summary>
    private static bool IsFlavouring(string text) =>
        FlavouringRegex().Match(text) is { Success: true } match
        && (match.Groups["of"] is not { Length: > 0 } of || of.Value == "rauch" || AllergenFreeFoods.Embedded.Contains(of.Value));

    /// <summary>What the ingest writes behind every line of a lactose-free product (<c>LACTOSE_FREE_MARK</c>).</summary>
    [GeneratedRegex(@" \(laktosefrei\)$")]
    private static partial Regex LactoseFreeRegex();

    [GeneratedRegex(@"^(?:bio )?(?:naehr)?hefe ?extrakt(?:e|pulver)?$")]
    private static partial Regex YeastExtractRegex();

    [GeneratedRegex(@"^(?:bio )?(?:(?:natuerliche|kuenstliche|naturidentische)[sn]? )?(?<of>\p{L}*?) ?(?:aroma|aromen|aromastoffe?)(?: mit anderen natuerlichen aromen)?$")]
    private static partial Regex FlavouringRegex();
}
