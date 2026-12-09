using DAOlicious.Data;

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
        _ = app.MapPost(LineMarketPath, (IFormCollection form, ShoppingListStore list, MarketStore markets, ShoppingProductStore products, TimeProvider time) =>
        {
            var market = form["market"].ToString().Trim();
            var favourite = markets.Favourites().FirstOrDefault(m => m.Id == market);
            var key = form["key"].ToString();
            if ((market.Length == 0 || favourite is not null) && list.SetLineMarket(key, market)
                && form["always"] == "1" && favourite is not null)
            {
                RememberMarket(products, list, key, favourite, time.GetUtcNow());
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

    /// <summary>
    /// "Immer dort kaufen": the item's product (11c) is from now on bought at
    /// <paramref name="market"/>, so the next line of it starts there. 11c remembers a product
    /// with its market; without a product there is nothing to move.
    /// </summary>
    private static void RememberMarket(ShoppingProductStore products, ShoppingListStore list, string key, Market market, DateTimeOffset at)
    {
        var line = ShoppingList.Merge(list.GetAll()).FirstOrDefault(l => l.Key == key);
        if (line is not null && ShoppingProductStore.For(products.All(), line.Name) is { } product
            && !ShoppingPriceStore.SameMarket(product.Market, market.Name))
        {
            // Moved, not copied: the old market's entry would otherwise compete as "usual".
            _ = products.Set(line.Name, "", product.Market, at);
            _ = products.Set(line.Name, product.Product, market.Name, at, product.Barcode);
        }
    }
}
