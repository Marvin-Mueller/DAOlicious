using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Shopping;

/// <summary>Why a market is suggested for a line (48c, docs/features/multi-market-trip.md).</summary>
public enum MarketSuggestionReason
{
    /// <summary>The household's product for the item is bought there (11c).</summary>
    Usual = 0,

    /// <summary>The household last paid less there than where the line would be bought now (#159, receipts 11a).</summary>
    Cheaper = 1,

    /// <summary>A free-from item (by its name), and a drugstore or organic shop is on the trip (48e).</summary>
    Kind = 2,
}

/// <summary>A suggested market for one open line, with the reason it is shown with.</summary>
/// <param name="Key">Merge key of the line.</param>
/// <param name="Name">Display name of the line.</param>
/// <param name="Market">The suggested market, one of the trip's.</param>
/// <param name="Reason">Which of the household's own data led to it.</param>
/// <param name="Product">The household's product bought there (<see cref="MarketSuggestionReason.Usual"/>).</param>
/// <param name="Price">Last price paid there (<see cref="MarketSuggestionReason.Cheaper"/>).</param>
/// <param name="Instead">Last price paid where the line would be bought now; null when the line is off the trip.</param>
public sealed record MarketSuggestion(
    string Key,
    string Name,
    Market Market,
    MarketSuggestionReason Reason,
    string? Product = null,
    PaidPrice? Price = null,
    PaidPrice? Instead = null);

/// <summary>
/// Suggested market per open line on a trip through several markets (48c): a pure ranking over
/// what the household stored itself, in this order: the usual market of its product (11c), a
/// lower last paid price (#159), the kind of shop for free-from items (48e).
/// Never a stock or availability claim and no shop data (rejected.md). Only lines that are not
/// yet placed at one of the trip's markets get one: a market a person chose stays. Pure, no I/O.
/// </summary>
public static partial class MarketSuggestions
{
    /// <summary>
    /// The suggestions for <paramref name="open"/> on <paramref name="trip"/> (current market
    /// first). <paramref name="products"/> is the product per merge key (newest = usual),
    /// <paramref name="prices"/> the last paid prices per price key, one per market.
    /// Empty with fewer than two markets on the trip.
    /// </summary>
    public static IReadOnlyList<MarketSuggestion> For(
        IReadOnlyList<ShoppingLine> open,
        IReadOnlyList<Market> trip,
        IReadOnlyDictionary<string, ItemProduct> products,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(prices);
        if (trip.Count < 2)
        {
            return [];
        }

        var onTrip = trip.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        List<MarketSuggestion> result = [];
        foreach (var line in open)
        {
            if (line.Done || (line.MarketId is { } id && onTrip.Contains(id)))
            {
                continue;
            }

            // "Anywhere" is bought at the current stop; a market off the trip is not bought on it.
            var buyAt = line.MarketId is null ? trip[0] : null;
            if (UsualHere(line, products, buyAt))
            {
                continue; // the household's own product is bought right here: a cheaper market never overrides it
            }

            if ((Usual(line, trip, products, buyAt) ?? Cheaper(line, trip, prices, buyAt) ?? Kind(line, trip, buyAt)) is { } suggestion)
            {
                result.Add(suggestion);
            }
        }

        return result;
    }

    /// <summary>
    /// An item whose name says it is free of lactose, gluten or milk. Being a substitute alone
    /// does not count: oil, juice or margarine are bought anywhere.
    /// </summary>
    public static bool IsFreeFrom(ShoppingLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return FreeFromName().IsMatch(line.Name);
    }

    /// <summary>The household's product for the item (11c) is bought at the current stop.</summary>
    private static bool UsualHere(ShoppingLine line, IReadOnlyDictionary<string, ItemProduct> products, Market? buyAt) =>
        buyAt is not null
        && products.TryGetValue(line.Key, out var product)
        && product.Market is { } name
        && ShoppingPriceStore.SameMarket(buyAt.Name, name);

    private static MarketSuggestion? Usual(ShoppingLine line, IReadOnlyList<Market> trip, IReadOnlyDictionary<string, ItemProduct> products, Market? buyAt)
    {
        if (!products.TryGetValue(line.Key, out var product) || product.Market is not { } name)
        {
            return null;
        }

        var market = trip.FirstOrDefault(m => ShoppingPriceStore.SameMarket(m.Name, name));
        return market is null || market == buyAt ? null
            : new MarketSuggestion(line.Key, line.Name, market, MarketSuggestionReason.Usual, Product: product.Product);
    }

    private static MarketSuggestion? Cheaper(ShoppingLine line, IReadOnlyList<Market> trip, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, Market? buyAt)
    {
        if (!prices.TryGetValue(ShoppingPriceStore.Key(line.Name), out var paid))
        {
            return null;
        }

        PaidPrice? At(Market market)
        {
            return paid.FirstOrDefault(p => ShoppingPriceStore.SameMarket(p.Market, market.Name));
        }

        var instead = buyAt is null ? null : At(buyAt);
        if (buyAt is not null && instead is null)
        {
            return null; // nothing to compare with: "lower" would be a guess
        }

        var best = trip
            .Where(m => m != buyAt && SameMoney(m, buyAt, trip))
            .Select(m => (Market: m, Price: At(m)))
            .Where(x => x.Price is not null && Comparable(x.Price, instead) && (instead is null || x.Price.Amount < instead.Amount))
            .OrderBy(x => x.Price!.Amount)
            .FirstOrDefault();
        return best.Market is null ? null
            : new MarketSuggestion(line.Key, line.Name, best.Market, MarketSuggestionReason.Cheaper, Price: best.Price, Instead: instead);
    }

    /// <summary>
    /// Stored prices carry no currency, so 4 euros and 4 francs look equal. On a trip across the
    /// border only markets with the same known currency are compared; elsewhere a market whose
    /// country is unknown counts like the others.
    /// </summary>
    private static bool SameMoney(Market market, Market? buyAt, IReadOnlyList<Market> trip) =>
        trip.Select(MarketCountry.Currency).OfType<string>().Distinct(StringComparer.Ordinal).Count() < 2
        || (buyAt is not null && MarketCountry.Currency(buyAt) is { } money && MarketCountry.Currency(market) == money);

    /// <summary>Two prices for different pack sizes (from receipts) say nothing about which is cheaper.</summary>
    private static bool Comparable(PaidPrice? a, PaidPrice? b) =>
        a?.Pack is null || b?.Pack is null || a.Pack == b.Pack;

    private static MarketSuggestion? Kind(ShoppingLine line, IReadOnlyList<Market> trip, Market? buyAt)
    {
        if (!IsFreeFrom(line) || (buyAt is not null && MarketKinds.Of(buyAt) != MarketKinds.Supermarket))
        {
            return null;
        }

        var market = trip.FirstOrDefault(m => m != buyAt && MarketKinds.Of(m) != MarketKinds.Supermarket);
        return market is null ? null : new MarketSuggestion(line.Key, line.Name, market, MarketSuggestionReason.Kind);
    }

    [GeneratedRegex(@"(laktose|lactose|gluten|milch)\s*-?\s*frei|(lactose|gluten|dairy)[- ]free|sin (lactosa|gluten)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FreeFromName();
}
