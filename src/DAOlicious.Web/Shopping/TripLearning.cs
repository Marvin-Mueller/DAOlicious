using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What a trip tells by itself (docs/features/learned-market.md): the market from the own brands of
/// the scanned products, and the product that is bought again. Runtime path: stored data only.
/// </summary>
public sealed class TripLearning(
    ShoppingListStore list, MarketStore markets, MarketWalkOrderStore walks, CheckedProductStore history,
    BoughtProductStore bought, Func<DateOnly> today)
{
    /// <summary>Products checked this recently belong to the same trip.</summary>
    public static readonly TimeSpan SameTrip = TimeSpan.FromHours(1);

    /// <summary>A market somebody ended by hand does not come back within this time.</summary>
    public static readonly TimeSpan EndedByHand = TimeSpan.FromHours(3);

    /// <summary>
    /// Without a market for the trip, own brands settle it: <see cref="OwnBrands.Enough"/> products of
    /// one chain, and one market of that chain that fits. A market already chosen always stays, and so
    /// does a list that is split between people.
    /// </summary>
    public void SettleMarket(IProductQuery products, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(products);
        if (list.TripMarketId() is not null || list.Together(now) is not null
            || OwnBrands.ChainOfTrip(history.Since(now - SameTrip).Select(code => products.Find(code)?.Brand)) is not { } chain)
        {
            return;
        }

        var fitting = markets.Favourites().Where(m => m.Chain == chain).ToList();
        var market = fitting is [var only] ? only : MarketTrip.Usual(fitting, walks.TripDays());
        if (market is not null && !(list.EndedTrip() is { } ended && ended.MarketId == market.Id && now - ended.At < EndedByHand))
        {
            list.ChooseTrip(market.Id);
        }
    }

    /// <summary>The line <paramref name="key"/> was ticked by a scan: it counts for the walk and as a trip, like a tapped one.</summary>
    public void Ticked(string key, DateTimeOffset now) =>
        ShoppingWalks.Record(list, walks, markets.FavouriteIds(), [(key, TimeSpan.Zero)], [], now);

    /// <summary>The product <paramref name="barcode"/> was put in the basket for the item <paramref name="name"/>.</summary>
    public void Bought(string name, string product, string? market, DateTimeOffset at, string barcode) =>
        bought.Note(name, product, market, today(), at, barcode);
}
