namespace DAOlicious.Web.Shopping;

/// <summary>
/// The learnt walk through a store (ADR 0079): writing down an item's aisle and forgetting what
/// the trips taught. Only the household's markets, like the walking order set by hand.
/// </summary>
public static class ShoppingWalkEndpoints
{
    /// <summary>Writes down (or clears) the aisle of an item at a market.</summary>
    public const string AislePath = "/einkauf/regal";

    /// <summary>Forgets the order learnt from the trips through a market.</summary>
    public const string ForgetPath = "/einkauf/laufweg/vergessen";

    /// <summary>Maps the endpoints (antiforgery-validated form posts).</summary>
    public static IEndpointRouteBuilder MapShoppingWalkEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapPost(AislePath, (IFormCollection form, MarketStore markets, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id))
            {
                walks.SetAisle(id, form["key"].ToString(), form["aisle"].ToString(), time.GetUtcNow());
            }

            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(ForgetPath, (IFormCollection form, MarketStore markets, MarketWalkOrderStore walks) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id))
            {
                walks.Forget(id);
            }

            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        return app;
    }
}
