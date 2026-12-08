namespace DAOlicious.Web.Shopping;

/// <summary>
/// One trip through several markets and a market per line (48b, docs/plans/multi-market-trip.md):
/// plain form posts like the aisle move. Only the household's favourite markets can be used;
/// everything else is ignored.
/// </summary>
public static class ShoppingMarketEndpoints
{
    /// <summary>Sets the market a line is bought at ("Wo kaufen?" in the item sheet); empty = anywhere.</summary>
    public const string LineMarketPath = "/einkauf/zeile-markt";

    /// <summary>Changes the trip's stops: <c>action</c> is <c>add</c> ("Auch hier"), <c>now</c> ("Jetzt hier") or <c>remove</c>.</summary>
    public const string StopPath = "/einkauf/runde";

    /// <summary>Anchor of the trip card, so the page comes back to it.</summary>
    private const string Back = ShoppingEndpoints.PagePath + "#trip-market-heading";

    /// <summary>Maps the two posts.</summary>
    public static IEndpointRouteBuilder MapShoppingMarketEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(LineMarketPath, (IFormCollection form, ShoppingListStore list, MarketStore markets) =>
        {
            var market = form["market"].ToString().Trim();
            if (market.Length == 0 || markets.FavouriteIds().Contains(market))
            {
                _ = list.SetLineMarket(form["key"].ToString(), market);
            }

            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(StopPath, (IFormCollection form, ShoppingListStore list, MarketStore markets) =>
        {
            var id = form["id"].ToString().Trim();
            if (markets.FavouriteIds().Contains(id))
            {
                var action = form["action"].ToString();
                if (action == "add")
                {
                    list.AddTripStop(id);
                }
                else if (action == "now")
                {
                    list.MakeTripStopCurrent(id);
                }
                else if (action == "remove")
                {
                    list.RemoveTripStop(id);
                }
            }

            return Results.LocalRedirect(Back);
        });

        return app;
    }
}
