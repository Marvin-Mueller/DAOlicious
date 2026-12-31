using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Components.Pages;

/// <summary>The shopping list page's helpers that need no markup.</summary>
public partial class ShoppingListPage
{
    /// <summary>
    /// The market a line is listed under: its market section's header, or the one trip market
    /// the trip card names. A note on the line then leaves that market out (declutter: market
    /// and aisle as headers, not on every row).
    /// </summary>
    private string? HereMarket(ShoppingLine line) => (line.Done, Sectioned, _tripMarkets.Count == 1) switch
    {
        (true, _, _) => null,
        (false, true, _) => MarketName(line.MarketId) ?? _trip?.Name,
        (false, false, true) => _tripMarkets[0].Name,
        _ => null,
    };

    /// <summary>
    /// Lines stand under their market's heading: with several markets, and also when all that is
    /// left belongs to a later stop than the one the trip card names.
    /// </summary>
    private bool Sectioned => _sections.Count > 1
        || (_open.Count > 0 && _trip is not null && _sections is [{ MarketId: { } only }] && only != _trip.Id);

    /// <summary>Prices are noted per market, so a line planned for another stop shows what it costs there.</summary>
    private readonly Dictionary<string, (IReadOnlyDictionary<string, PaidPrice> Last, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Others)> _pricesAt = [with(StringComparer.Ordinal)];

    private PaidPrice? PriceOf(ShoppingLine line) => ShoppingPriceStore.For(PricesAt(line).Last, line.Name);

    private IReadOnlyList<PaidPrice> OtherPrices(ShoppingLine line) =>
        PricesAt(line).Others.TryGetValue(ShoppingPriceStore.Key(line.Name), out var others) ? others : [];

    private (IReadOnlyDictionary<string, PaidPrice> Last, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Others) PricesAt(ShoppingLine line)
    {
        var market = _favourites.FirstOrDefault(m => m.Id == line.MarketId) ?? _trip;
        if (!_pricesAt.TryGetValue(market?.Id ?? "", out var prices))
        {
            _pricesAt[market?.Id ?? ""] = prices = (Prices.All(market), Prices.Elsewhere(market));
        }

        return prices;
    }
}
