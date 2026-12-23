using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The household's own product that the scan answer names when the scanned one does not suit
/// (ADR 0032). Only a product kept from a scan can be named: its stored label is rated for the
/// same people, and it has to be Green without a "may contain" note that concerns them. A typed
/// product has no label, so nothing is claimed about it. Runtime path: stored rows only.
/// </summary>
public static class OwnProductOffer
{
    /// <summary>The best own product of the same kind that suits everyone, or null.</summary>
    /// <param name="scanned">The scanned product.</param>
    /// <param name="audience">Settings of the people of "Today for".</param>
    /// <param name="kept">The household's product per item (<see cref="ShoppingProductStore.All"/>).</param>
    /// <param name="products">The stored products.</param>
    public static ItemProduct? Find(ProductReadModel scanned, IReadOnlyList<IntoleranceSettings> audience,
        IReadOnlyDictionary<string, ItemProduct> kept, IProductQuery products)
    {
        ArgumentNullException.ThrowIfNull(scanned);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(products);
        return ProductAnswer.For(scanned.Facts, audience).Verdict != Verdict.Red
            ? null
            : OwnProductMatch
                .Find(scanned.Name, scanned.Barcode, kept.Values.Select(p => new ScanListLine(p.Item, p.Item, p.Barcode)))
                .Where(item => products.Find(item.Barcode!) is { } own && Suits(own, audience))
                .Select(item => kept[item.Key])
                .FirstOrDefault();
    }

    private static bool Suits(ProductReadModel product, IReadOnlyList<IntoleranceSettings> audience) =>
        ProductAnswer.For(product.Facts, audience) is
        {
            Verdict: Verdict.Green, AvoidedTraces: FoodTraits.None, GlutenMayBeWheat: false, GlutenMayBeRye: false,
        };
}
