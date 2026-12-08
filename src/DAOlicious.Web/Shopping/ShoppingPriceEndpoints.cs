namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Note prices" under the ticked-off lines of the shopping list: a plain form post with one
/// amount per line (antiforgery via <c>UseAntiforgery()</c>, form parameter). Back to the list
/// with <c>?preise=&lt;count&gt;</c>, which shows a short confirmation.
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
            var market = MarketTrip.Chosen(markets.Favourites(), list.TripMarketId())?.Name;
            var noted = prices.Note(typed, market, time.GetUtcNow());
            return Results.LocalRedirect($"{ShoppingEndpoints.PagePath}?{NotedParam}={noted}");
        });

        return app;
    }
}
