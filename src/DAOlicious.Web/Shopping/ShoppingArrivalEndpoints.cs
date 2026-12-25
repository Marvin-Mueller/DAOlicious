using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>A market the phone may be at.</summary>
/// <param name="Id">Id of the market.</param>
/// <param name="Lat">Latitude.</param>
/// <param name="Lon">Longitude.</param>
public sealed record MarketPlace(string Id, double Lat, double Lon);

/// <summary>Answer of <see cref="ShoppingArrivalEndpoints.PlacesPath"/>.</summary>
/// <param name="Open">Lines still to buy; without any the list does not open by itself.</param>
/// <param name="Trip">The trip's current market, if any.</param>
/// <param name="Markets">The household's markets with a place, without those known to be closed now.</param>
public sealed record ShoppingPlaces(int Open, string? Trip, IReadOnlyList<MarketPlace> Markets);

/// <summary>
/// Opening the app in a shop (docs/features/in-store.md): the phone asks for the places of the
/// household's markets, compares them with its own position (js/in-store.js) and reports only the
/// market it is at. The position itself never reaches the server.
/// </summary>
public static class ShoppingArrivalEndpoints
{
    /// <summary>What the phone needs to decide whether it is in a shop.</summary>
    public const string PlacesPath = "/shopping/places";

    /// <summary>The phone is at a market: it becomes the trip's current one.</summary>
    public const string ArrivedPath = "/shopping/arrived";

    /// <summary>Somebody who ticked a line at another market this recently is still shopping there.</summary>
    public static readonly TimeSpan StillThere = TimeSpan.FromMinutes(30);

    /// <summary>Maps the endpoints.</summary>
    public static IEndpointRouteBuilder MapShoppingArrivalEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapGet(PlacesPath, (HttpContext ctx, ShoppingListStore list, MarketStore markets, FeatureAreaStore areas, AudienceResolver audiences) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var open = areas.Get().Shows(FeatureArea.Shopping) ? ShoppingList.Merge(list.GetAll()).Count(l => !l.Done) : 0;
            return Results.Json(new ShoppingPlaces(open, list.TripMarketId(), Visitable(markets.Favourites(), audiences.LocalNow())));
        });

        _ = app.MapPost(ArrivedPath, (IFormCollection form, ShoppingListStore list, MarketStore markets, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id) && !ShoppingElsewhere(list.TripMarketId(), id, walks, time.GetUtcNow()))
            {
                list.ArriveAt(id);
            }

            return Results.NoContent();
        });

        return app;
    }

    /// <summary>The markets that have a place and are not known to be closed at <paramref name="now"/>.</summary>
    public static IReadOnlyList<MarketPlace> Visitable(IEnumerable<Market> markets, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(markets);
        return [.. markets
            // An own shop added by name alone has no place (0, 0).
            .Where(m => (m.Lat != 0 || m.Lon != 0) && OpeningStatus.Of(m.Hours, m.HoursComplete, now).State is not (OpeningState.Closed or OpeningState.Opens))
            .Select(m => new MarketPlace(m.Id, m.Lat, m.Lon))];
    }

    /// <summary>
    /// The trip belongs to the whole household: one person passing a shop must not take the list
    /// away from another who is ticking lines at the market chosen for it.
    /// </summary>
    private static bool ShoppingElsewhere(string? trip, string id, MarketWalkOrderStore walks, DateTimeOffset now) =>
        trip is not null && trip != id && walks.LastTickAt(trip) is { } last && now - last < StillThere;
}
