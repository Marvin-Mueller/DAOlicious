using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// One trip through several markets and a market per line (48b, docs/features/multi-market-trip.md):
/// plain form posts like the aisle move. Only the household's favourite markets can be used;
/// everything else is ignored.
/// </summary>
public static class ShoppingMarketEndpoints
{
    /// <summary>Sets the market a line is bought at ("Wo kaufen?" in the item sheet); empty = anywhere.</summary>
    public const string LineMarketPath = "/shopping/line-market";

    /// <summary>Changes the trip's stops: <c>step</c> is <c>add</c> ("Auch hier"), <c>now</c> ("Jetzt hier"), <c>remove</c> or <c>order</c> (48d, the whole trip by opening hours).</summary>
    public const string StopPath = "/shopping/trip";

    /// <summary>Takes the suggested market (48c) of the line <c>key</c>, or of every line with <c>all=1</c>.</summary>
    public const string SuggestPath = "/shopping/market-suggestion";

    /// <summary>Query flag after a take from the suggestion block (48c): the block renders open again.</summary>
    public const string SuggestParam = "suggestion";

    /// <summary>Anchor of the trip card, so the page comes back to it.</summary>
    private const string Back = ShoppingEndpoints.PagePath + "#trip-market-heading";

    /// <summary>Maps the posts.</summary>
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

        _ = app.MapPost(StopPath, (IFormCollection form, ShoppingListStore list, MarketStore markets, AudienceResolver audiences) =>
        {
            var id = form["id"].ToString().Trim();
            if (form["step"] == "order")
            {
                // Computed again here from the stored hours, so the order is the one for now.
                list.ReorderTrip([.. TripRoute.Order(TripMarkets(list, markets.Favourites()), audiences.LocalNow()).Select(m => m.Id)]);
            }
            else if (markets.FavouriteIds().Contains(id))
            {
                var step = form["step"].ToString();
                if (step == "add")
                {
                    list.AddTripStop(id);
                }
                else if (step == "now")
                {
                    list.MakeTripStopCurrent(id);
                }
                else if (step == "remove")
                {
                    list.RemoveTripStop(id);
                }
            }

            return Results.LocalRedirect(Back);
        });

        _ = app.MapPost(SuggestPath, (IFormCollection form, ShoppingListStore list, MarketStore markets, ShoppingProductStore products, Currencies.PriceBook prices, Abroad.BorderView border) =>
        {
            // Computed again here, so only a suggestion the page could show is taken.
            var key = form["key"].ToString();
            var all = form["all"] == "1";
            var open = ShoppingList.Merge(list.GetAll()).Where(l => !l.Done).ToList();
            foreach (var suggestion in Suggestions(open, list, markets, products, prices, border).Where(s => all || s.Key == key))
            {
                _ = list.SetLineMarket(suggestion.Key, suggestion.Market.Id);
            }

            return Results.LocalRedirect($"{ShoppingEndpoints.PagePath}?{SuggestParam}=1#shop-suggest");
        });

        return app;
    }

    /// <summary>The trip's markets in order, favourites only (a market taken off the favourites drops out).</summary>
    public static IReadOnlyList<Market> TripMarkets(ShoppingListStore list, IReadOnlyList<Market> favourites)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(favourites);
        return [.. list.TripMarketIds().Select(id => favourites.FirstOrDefault(m => m.Id == id)).OfType<Market>()];
    }

    /// <summary>The market suggestions (48c) for the open lines on the household's current trip.</summary>
    public static IReadOnlyList<MarketSuggestion> Suggestions(
        IReadOnlyList<ShoppingLine> open, ShoppingListStore list, MarketStore markets, ShoppingProductStore products, Currencies.PriceBook prices, Abroad.BorderView border)
    {
        ArgumentNullException.ThrowIfNull(border);
        ArgumentNullException.ThrowIfNull(markets);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(prices);
        var trip = TripMarkets(list, markets.Favourites());
        return trip.Count < 2 ? [] : MarketSuggestions.For(open, trip, products.All(), prices.ByItem(), border.Final);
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
