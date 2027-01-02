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

    /// <summary>A little is missing there for the export slip, and the item was bought there before (docs/features/shopping-abroad.md, 2b).</summary>
    Slip = 3,
}

/// <summary>A suggested market for one open line, with the reason it is shown with.</summary>
/// <param name="Key">Merge key of the line.</param>
/// <param name="Name">Display name of the line.</param>
/// <param name="Market">The suggested market, one of the trip's.</param>
/// <param name="Reason">Which of the household's own data led to it.</param>
/// <param name="Product">The household's product bought there (<see cref="MarketSuggestionReason.Usual"/>).</param>
/// <param name="Price">Last price paid there (<see cref="MarketSuggestionReason.Cheaper"/>).</param>
/// <param name="Gap">How much lower it is there in the end; null when the line is off the trip.</param>
/// <param name="Over">The limit its receipt gets over (<see cref="MarketSuggestionReason.Slip"/>).</param>
/// <param name="Also">Further lines that only help together with this one; they are taken with the same tap.</param>
public sealed record MarketSuggestion(
    string Key,
    string Name,
    Market Market,
    MarketSuggestionReason Reason,
    string? Product = null,
    PaidPrice? Price = null,
    PriceGap? Gap = null,
    decimal? Over = null,
    IReadOnlyList<ShoppingLine>? Also = null)
{
    /// <summary>Merge keys of every line it moves.</summary>
    public IEnumerable<string> Keys => [Key, .. (Also ?? []).Select(l => l.Key)];

    /// <summary>Display names of every line it moves.</summary>
    public string Names => string.Join(", ", [Name, .. (Also ?? []).Select(l => l.Name)]);
}

/// <summary>
/// Suggested market per open line on a trip through several markets (48c): a pure ranking over
/// what the household stored itself, in this order: the usual market of its product (11c), a
/// lower last paid price (#159), the kind of shop for free-from items (48e). Last come lines that lift
/// a shop abroad over the export slip's limit.
/// Never a stock or availability claim and no shop data (rejected.md). Only lines that are not
/// yet placed at one of the trip's markets get one: a market a person chose stays. Pure, no I/O.
/// </summary>
public static partial class MarketSuggestions
{
    /// <summary>More than this missing for an export slip is no "almost", and more lines than this no small move.</summary>
    private const int MaxMissing = 15, MaxMoved = 3;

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

        foreach (var shop in trip.Skip(1))
        {
            var free = open.Where(l => result.TrueForAll(r => !r.Keys.Contains(l.Key)));
            if (ForTheSlip(shop, free, trip[0], products, prices, costs, ref room) is { } together)
            {
                result.Add(together);
            }
        }

        return result;
    }

    /// <summary>
    /// The fewest lines that lift a shop just below the export slip's limit over it: bought there before, not
    /// dearer there, nobody's usual buy elsewhere. One suggestion for all of them, a part would bring nothing. Counts only what
    /// is open and placed there already: what is ticked may be paid, and another suggestion may never be taken.
    /// </summary>
    private static MarketSuggestion? ForTheSlip(
        Market shop, IEnumerable<ShoppingLine> lines, Market buyAt, IReadOnlyDictionary<string, ItemProduct> products,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, FinalPrices final, ref BorderRoom room)
    {
        if (!final.IsAbroad(shop) || final.SlipAt(shop) is not { } slip || final.OpenAt(shop) <= 0 || AlmostThere(final, buyAt))
        {
            return null;
        }

        var missing = slip.Over - final.OpenAt(shop);
        if (missing is < 0 or > MaxMissing)
        {
            return null;
        }

        var movable = lines
            .Where(l => !l.Done && l.MarketId is null
                && (!products.TryGetValue(l.Key, out var product) || product.Market is not { } usual || ShoppingPriceStore.SameMarket(shop.Name, usual)))
            .Select(l => (Line: l, There: PriceAt(l, shop, prices), Here: PriceAt(l, buyAt, prices)))
            .Where(x => x.There is not null && (x.Here is null || final.Compare(x.Here, x.There) is null))
            .Select(x => (x.Line, Price: x.There!, Cost: FinalPrices.CostOf(x.Line, x.There!)))
            .OrderByDescending(x => x.Cost)
            .ToList();
        // One that is enough by itself and no dearer than needed, else the dearest first.
        var chosen = movable.FindAll(x => x.Cost > missing) is { Count: > 0 } enough ? [enough[^1]] : movable.Take(MaxMoved).ToList();
        for (var i = chosen.Count - 1; i > 0 && chosen.Take(i).Sum(x => x.Cost) > missing; i--)
        {
            chosen.RemoveAt(i);
        }

        var trial = room.Copy();
        if (chosen.Sum(x => x.Cost) <= missing || !chosen.TrueForAll(x => trial.Take(x.Line, shop, buyAt, x.Price)))
        {
            return null;
        }

        room = trial;
        return new MarketSuggestion(chosen[0].Line.Key, chosen[0].Line.Name, shop, MarketSuggestionReason.Slip, Over: slip.Over, Also: [.. chosen.Skip(1).Select(x => x.Line)]);
    }

    /// <summary>The current stop is just below its own limit: nothing is taken from it.</summary>
    private static bool AlmostThere(FinalPrices final, Market shop) =>
        final.IsAbroad(shop) && final.SlipAt(shop) is { } slip && slip.Over - final.SumAt(shop) is >= 0 and <= MaxMissing;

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
