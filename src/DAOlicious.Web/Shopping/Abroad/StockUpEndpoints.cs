using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// What is worth buying ahead on the household's trip, for the page and the post that takes it
/// (docs/features/shopping-abroad.md, stage 4).
/// </summary>
public sealed class StockUpView(
    ShoppingListStore list, MarketStore markets, BuyingHabitStore habits, PantryStore pantry, Currencies.PriceBook prices, BorderView border, AudienceResolver audiences)
{
    /// <summary>The suggestions, the biggest saving first; empty without a shop abroad on the trip.</summary>
    public IReadOnlyList<StockSuggestion> All => field ??= StockUp.For(
        habits.All(), ShoppingList.Merge(list.GetAll()), pantry.All(), ShoppingMarketEndpoints.TripMarkets(list, markets.Favourites()),
        prices.ByItem(), border.Final, StockFoods.Default, audiences.Today());
}

/// <summary>Takes a suggestion over onto the list.</summary>
public static class StockUpEndpoints
{
    /// <summary>Form post with the merge key of the item (<c>key</c>).</summary>
    public const string Path = "/shopping/stock-up";

    /// <summary>Query parameter that keeps the block open after a take.</summary>
    public const string TakenParam = "stock";

    /// <summary>Maps the post.</summary>
    public static IEndpointRouteBuilder MapStockUpEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (IFormCollection form, HttpContext ctx, ShoppingListStore list, StockUpView stock) =>
        {
            // Worked out again here, so only a suggestion the page could show is taken.
            var key = form["key"].ToString();
            if (stock.All.FirstOrDefault(s => s.Key == key) is { } taken)
            {
                list.AddStock(taken, Accounts.SignedIn.Account(ctx)?.Name);
            }

            return Results.LocalRedirect($"{ShoppingEndpoints.PagePath}?{TakenParam}=1#shop-stock");
        });
        return app;
    }
}
