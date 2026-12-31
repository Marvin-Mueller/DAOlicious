using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>A market the phone may be at.</summary>
/// <param name="Id">Id of the market.</param>
/// <param name="Lat">Latitude.</param>
/// <param name="Lon">Longitude.</param>
/// <param name="Shut">Known to be closed now. Named rather than left out: the phone keeps the answer for a visit without a signal, on another day.</param>
public sealed record MarketPlace(string Id, double Lat, double Lon, bool Shut);

/// <summary>Answer of <see cref="ShoppingArrivalEndpoints.PlacesPath"/>.</summary>
/// <param name="Open">Lines still to buy; without any the list does not open by itself.</param>
/// <param name="Trip">The trip's current market, if any.</param>
/// <param name="Markets">The household's markets with a place.</param>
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

    /// <summary>A tick reaches the store a moment after the tap that the phone remembers.</summary>
    private static readonly TimeSpan OnItsWay = TimeSpan.FromSeconds(15);

    /// <summary>Maps the endpoints.</summary>
    public static IEndpointRouteBuilder MapShoppingArrivalEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapGet(PlacesPath, (HttpContext ctx, ShoppingListStore list, MarketStore markets, FeatureAreaStore areas, AudienceResolver audiences) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            var open = areas.Get().Shows(FeatureArea.Shopping) ? ShoppingList.Merge(list.GetAll()).Count(l => !l.Done) : 0;
            return Results.Json(new ShoppingPlaces(open, list.TripMarketId(), Places(markets.Favourites(), audiences.LocalNow())));
        });

        _ = app.MapPost(ArrivedPath, (IFormCollection form, ShoppingListStore list, MarketStore markets, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var id = form["id"].ToString();
            var now = time.GetUtcNow();
            DateTimeOffset? ownTick = int.TryParse(form["ticked"], NumberStyles.None, CultureInfo.InvariantCulture, out var ago) ? now.AddSeconds(-ago) : null;
            if (!markets.FavouriteIds().Contains(id) || TakenByOthers(list, id, walks, now, ownTick))
            {
                return Results.Conflict();
            }

            list.ArriveAt(id);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>The markets that have a place, and whether they are known to be closed at <paramref name="now"/>.</summary>
    public static IReadOnlyList<MarketPlace> Places(IEnumerable<Market> markets, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(markets);
        return [.. markets
            // An own shop added by name alone has no place (0, 0).
            .Where(m => m.Lat != 0 || m.Lon != 0)
            .Select(m => new MarketPlace(m.Id, m.Lat, m.Lon, OpeningStatus.Of(m, now).State is OpeningState.Closed or OpeningState.Opens))];
    }

    /// <summary>
    /// The trip belongs to the whole household: one person passing a shop must not end a list that
    /// is split between people, nor take it away from another who is ticking lines at the market
    /// chosen for it. <paramref name="ownTick"/> is when the arriving phone ticked last: if nobody
    /// ticked after it, that person has simply gone on to the next shop.
    /// </summary>
    private static bool TakenByOthers(ShoppingListStore list, string id, MarketWalkOrderStore walks, DateTimeOffset now, DateTimeOffset? ownTick) =>
        list.TripMarketId() is { } trip && trip != id
        && (list.Together(now) is not null
            || (walks.LastTickAt(trip) is { } last && now - last < StillThere && !(last - ownTick <= OnItsWay)));
}
