using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>One stored product (ADR 0032): what the ingest read and rated from its label.</summary>
/// <param name="Barcode">GTIN, normalised to 13 or 14 digits.</param>
/// <param name="Name">Product name as Open Food Facts has it.</param>
/// <param name="Brand">Brand(s).</param>
/// <param name="Quantity">Package size as printed ("500 g").</param>
/// <param name="State">What the ingest could read.</param>
/// <param name="Lines">The label's lines in label order.</param>
/// <param name="Flags">Flags of the potentially problematic lines.</param>
/// <param name="Unknown">Canonical names the knowledge base does not know.</param>
/// <param name="Traces">
/// Trait names of the "may contain" list, with the <see cref="GlutenGrains"/> its gluten is from.
/// </param>
/// <param name="LactoseFree">True when a lactose-free claim was recognised.</param>
/// <param name="SourceModified">Last change at Open Food Facts; null when unknown.</param>
/// <param name="FetchedAt">When the ingest fetched it (for a label photo: when the checked list was saved).</param>
/// <param name="FromLabel">
/// True when the list comes from the household's own label photo, checked by a person, instead of
/// Open Food Facts (<c>product_labels</c>, schema 13).
/// </param>
public sealed record ProductReadModel(
    string Barcode,
    string Name,
    string Brand,
    string Quantity,
    ProductState State,
    IReadOnlyList<ProductLabelLine> Lines,
    IReadOnlyList<FlaggedIngredientDto> Flags,
    IReadOnlyList<string> Unknown,
    IReadOnlyList<string> Traces,
    bool LactoseFree,
    DateTimeOffset? SourceModified,
    DateTimeOffset FetchedAt,
    bool FromLabel = false)
{
    /// <summary>The domain facts the answer is computed from.</summary>
    [JsonIgnore]
    public ProductFacts Facts => new(
        State,
        Lines,
        [.. Flags.Select(RecipeEvaluation.ToDomain)],
        Unknown,
        RecipeEvaluation.ParseTraits(Traces),
        LactoseFree,
        ParseGrains(Traces));

    private static GlutenGrains ParseGrains(IEnumerable<string> names) =>
        names.Aggregate(GlutenGrains.None, (all, name) =>
            Enum.TryParse<GlutenGrains>(name, ignoreCase: true, out var grain) && Enum.IsDefined(grain) ? all | grain : all);

    /// <summary>The date the shown data is from: the product's last change, else the fetch or save.</summary>
    [JsonIgnore]
    public DateTimeOffset DataDate => FromLabel ? FetchedAt : SourceModified ?? FetchedAt;
}

/// <summary>Answer and "why" rows of a product for an audience: the pure rule plus the stored flags.</summary>
public static class ProductEvaluation
{
    /// <summary>The answer and the stored flags behind its problems, or behind a Yellow from small amounts (label order).</summary>
    public static (ProductAnswer Answer, IReadOnlyList<FlaggedIngredientDto> Reasons) Evaluate(
        ProductReadModel product, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(audience);
        var answer = ProductAnswer.For(product.Facts, audience);
        IReadOnlyList<FlaggedIngredientDto> reasons = answer switch
        {
            { Problems.Count: > 0 } =>
                [.. product.Flags.Where(f => VerdictRule.IsProblematicForAny(RecipeEvaluation.ToDomain(f), audience))],
            { Lifted.Count: > 0 } =>
                [.. product.Flags.Where(f => VerdictRule.IsLiftedBySmallAmount(RecipeEvaluation.ToDomain(f), audience))],
            _ => [],
        };
        return (answer, reasons);
    }
}
