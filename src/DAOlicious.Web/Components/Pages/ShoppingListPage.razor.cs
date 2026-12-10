using DAOlicious.Data;

namespace DAOlicious.Web.Components.Pages;

/// <summary>The shopping list page's helpers that need no markup.</summary>
public partial class ShoppingListPage
{
    /// <summary>
    /// The market a line is listed under: its market section's header, or the one trip market
    /// the trip card names. A note on the line then leaves that market out (declutter: market
    /// and aisle as headers, not on every row).
    /// </summary>
    private string? HereMarket(ShoppingLine line) => (line.Done, _sections.Count > 1, _tripMarkets.Count == 1) switch
    {
        (true, _, _) => null,
        (false, true, _) => MarketName(line.MarketId),
        (false, false, true) => _tripMarkets[0].Name,
        _ => null,
    };
}
