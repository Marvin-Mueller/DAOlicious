namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Note prices" under the ticked-off lines of the shopping list: a plain form post with one
/// amount per line (antiforgery via <c>UseAntiforgery()</c>, form parameter). Back to the list
/// with <c>?preise=&lt;count&gt;</c>, which shows a short confirmation. The receipt check
/// (<c>/einkauf/beleg</c>, ADR 0030) posts the same form with the receipt's market and date.
/// </summary>
public static class ShoppingPriceEndpoints
{
    /// <summary>Where the form posts.</summary>
    public const string Path = "/einkauf/preise";

    /// <summary>Query key of the confirmation on the list.</summary>
    public const string NotedParam = "preise";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static IEndpointRouteBuilder MapShoppingPriceEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (IFormCollection form, ShoppingListStore list, MarketStore markets, ShoppingPriceStore prices, TimeProvider time) =>
        {
            var names = form["name"];
            var amounts = form["price"];
            var typed = Enumerable.Range(0, Math.Min(Math.Min(names.Count, amounts.Count), ShoppingEndpoints.MaxSyncChanges))
                .Select(i => (names[i], amounts[i]));
            var now = time.GetUtcNow();
            // From the receipt check (/einkauf/beleg): the market and date the person confirmed there.
            var fromReceipt = form.ContainsKey(Receipts.ReceiptCheck.Marker);
            var market = fromReceipt
                ? markets.Favourites().FirstOrDefault(m => m.Id == form["market"].ToString())?.Name
                : MarketTrip.Chosen(markets.Favourites(), list.TripMarketId())?.Name;
            var at = fromReceipt ? Receipts.ReceiptCheck.At(form["date"], now) : now;
            var noted = prices.Note(typed, market, at);
            return Results.LocalRedirect(fromReceipt
                ? $"{Receipts.ReceiptCheck.PagePath}?{NotedParam}={noted}"
                : $"{ShoppingEndpoints.PagePath}?{NotedParam}={noted}");
        });

        return app;
    }
}
