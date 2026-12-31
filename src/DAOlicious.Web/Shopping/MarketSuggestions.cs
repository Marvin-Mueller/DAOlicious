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
/// <param name="Gap">How much lower it is there in the end; null when the line is off the trip.</param>
public sealed record MarketSuggestion(
    string Key,
    string Name,
    Market Market,
    MarketSuggestionReason Reason,
    string? Product = null,
    PaidPrice? Price = null,
    PriceGap? Gap = null);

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
    /// <paramref name="prices"/> the last paid prices per price key, one per market, all in one currency.
    /// <paramref name="final"/> says what a price means in the end (null: as it is).
    /// Empty with fewer than two markets on the trip.
    /// </summary>
    public static IReadOnlyList<MarketSuggestion> For(
        IReadOnlyList<ShoppingLine> open,
        IReadOnlyList<Market> trip,
        IReadOnlyDictionary<string, ItemProduct> products,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices,
        FinalPrices? final = null)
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
        var costs = final ?? new FinalPrices(null, [], null, new BorderParty([], 0, 1), default);
        var room = costs.Room();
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

            if ((Usual(line, trip, products, prices, buyAt, room) ?? Cheaper(line, trip, prices, buyAt, costs, room) ?? Kind(line, trip, prices, buyAt, room)) is { } suggestion)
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

    private static MarketSuggestion? Usual(ShoppingLine line, IReadOnlyList<Market> trip, IReadOnlyDictionary<string, ItemProduct> products, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, Market? buyAt, BorderRoom room)
    {
        if (!products.TryGetValue(line.Key, out var product) || product.Market is not { } name)
        {
            return null;
        }

        var market = trip.FirstOrDefault(m => ShoppingPriceStore.SameMarket(m.Name, name));
        return market is null || market == buyAt || !room.Take(line, market, buyAt, PriceAt(line, market, prices)) ? null
            : new MarketSuggestion(line.Key, line.Name, market, MarketSuggestionReason.Usual, Product: product.Product);
    }

    private static MarketSuggestion? Cheaper(ShoppingLine line, IReadOnlyList<Market> trip, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, Market? buyAt, FinalPrices final, BorderRoom room)
    {
        var instead = buyAt is null ? null : PriceAt(line, buyAt, prices);
        if (buyAt is not null && instead is null)
        {
            return null; // nothing to compare with: "lower" would be a guess
        }

        var cheaper = trip
            .Where(m => m != buyAt)
            .Select(m => (Market: m, Price: PriceAt(line, m, prices)))
            .Where(x => x.Price is not null)
            .Select(x => (x.Market, x.Price, Gap: instead is null ? null : final.Compare(x.Price!, instead)))
            .Where(x => instead is null || x.Gap is not null)
            .OrderByDescending(x => x.Gap?.Percent)
            .ThenBy(x => x.Price!.Amount);
        foreach (var (market, price, gap) in cheaper)
        {
            // Where a limit speaks against the best one, the next best may still be allowed.
            if (room.Take(line, market, buyAt, price))
            {
                return new MarketSuggestion(line.Key, line.Name, market, MarketSuggestionReason.Cheaper, Price: price, Gap: gap);
            }
        }

        return null;
    }

    private static PaidPrice? PriceAt(ShoppingLine line, Market market, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices) =>
        prices.TryGetValue(ShoppingPriceStore.Key(line.Name), out var paid)
            ? paid.FirstOrDefault(p => ShoppingPriceStore.IsFrom(p, market.Name, MarketCountry.Currency(market)))
            : null;

    private static MarketSuggestion? Kind(ShoppingLine line, IReadOnlyList<Market> trip, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, Market? buyAt, BorderRoom room)
    {
        if (!IsFreeFrom(line) || (buyAt is not null && MarketKinds.Of(buyAt) != MarketKinds.Supermarket))
        {
            return null;
        }

        var market = trip.FirstOrDefault(m => m != buyAt && MarketKinds.Of(m) != MarketKinds.Supermarket);
        return market is null || !room.Take(line, market, buyAt, PriceAt(line, market, prices)) ? null : new MarketSuggestion(line.Key, line.Name, market, MarketSuggestionReason.Kind);
    }

    [GeneratedRegex(@"(laktose|lactose|gluten|milch)\s*-?\s*frei|(lactose|gluten|dairy)[- ]free|sin (lactosa|gluten)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FreeFromName();
}
