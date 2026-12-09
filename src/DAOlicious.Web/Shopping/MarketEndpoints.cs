using System.Globalization;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Shopping;

/// <summary>Form posts of the markets page: load markets near the browser's location, mark favourites, add own shops, keep notes.</summary>
public static class MarketEndpoints
{
    /// <summary>Page of the markets.</summary>
    public const string PagePath = "/einkauf/maerkte";

    /// <summary>Maps the market routes.</summary>
    public static IEndpointRouteBuilder MapMarketEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost($"{PagePath}/laden", async (IFormCollection form, IMarketLoader loader, MarketStore markets, CancellationToken ct) =>
        {
            var location = ParseLocation(form);
            if (location is not var (lat, lon))
            {
                return Results.LocalRedirect($"{PagePath}?fehler=ort");
            }

            var radius = int.TryParse(form["radius"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)
                ? r
                : MarketRadius.DefaultM;
            var fromMap = form["origin"] == MarketSnapshot.FromMap;
            var result = await loader.LoadAsync(new MarketSearch(lat, lon, radius, fromMap, markets.MarketsPath), ct).ConfigureAwait(false);
            return Results.LocalRedirect(result switch
            {
                MarketLoad.Loaded => PagePath,
                MarketLoad.TooSoon => $"{PagePath}?fehler=warten",
                MarketLoad.Failed or _ => $"{PagePath}?fehler=laden",
            });
        });

        // Chain chips: one chain on or off, or "All" to clear the choice (cookie per device).
        _ = app.MapPost($"{PagePath}/ketten", (HttpContext ctx, IFormCollection form) =>
        {
            var chosen = form.ContainsKey("alle")
                ? new HashSet<string>()
                : MarketChains.Toggle(MarketChains.Parse(ctx.Request.Cookies[MarketChains.Cookie]), form["kette"]);
            if (MarketChains.Format(chosen) is { } value)
            {
                PreferenceCookie.Append(ctx, MarketChains.Cookie, value);
            }
            else
            {
                ctx.Response.Cookies.Delete(MarketChains.Cookie);
            }

            return Results.LocalRedirect($"{PagePath}?{ChainsParam}=1");
        });

        _ = app.MapPost($"{PagePath}/favorit", (IFormCollection form, MarketStore markets) =>
        {
            markets.ToggleFavourite(form["id"].ToString());
            return Results.LocalRedirect(form["zurueck"] == ShoppingEndpoints.PagePath ? ShoppingEndpoints.PagePath : PagePath);
        });

        // An own shop the chain search does not find (wish 48f): a favourite with an id of its own.
        _ = app.MapPost($"{PagePath}/eigener", (IFormCollection form, MarketStore markets) =>
        {
            var place = ParseLocation(form);
            return Results.LocalRedirect(OwnMarket.Create(form["name"], form["address"], form["kind"], place?.Lat, place?.Lon) switch
            {
                null => $"{PagePath}?fehler=eigener",
                var market when markets.AddOwn(market) => BackTo(MarketParam, market.Id),
                _ => $"{PagePath}?fehler=eigene-voll",
            });
        });

        // Notes only for favourites: the household's own markets, which also show them.
        _ = app.MapPost($"{PagePath}/notiz", (HttpContext ctx, IFormCollection form, MarketStore markets, MarketNoteStore notes, TimeProvider time) =>
        {
            var id = form["id"].ToString();
            if (markets.FavouriteIds().Contains(id))
            {
                _ = notes.Add(id, form["text"], SignedIn.Account(ctx)?.Name, time.GetUtcNow());
            }

            return Results.LocalRedirect(BackTo(MarketParam, id));
        });

        _ = app.MapPost($"{PagePath}/notiz/loeschen", (IFormCollection form, MarketNoteStore notes) =>
        {
            var id = form["id"].ToString();
            notes.Remove(id, form["note"]);
            // The sheet opens again, so several notes can go in a row.
            return Results.LocalRedirect(BackTo(NotesParam, id));
        });

        return app;
    }

    /// <summary>Query parameter: the market whose row the page scrolls to (after a new note).</summary>
    public const string MarketParam = "markt";

    /// <summary>Query parameter: back from a chain chip, the page scrolls to the chips.</summary>
    public const string ChainsParam = "ketten";

    /// <summary>Query parameter: the market whose notes sheet opens again (after a delete).</summary>
    public const string NotesParam = "notizen";

    /// <summary>
    /// Back to the markets page, naming the market in <paramref name="param"/> (a fragment is
    /// lost in enhanced navigation). Ids are OSM ids ("node/1") or own shops ("own/1a2b3c4d5e"); anything else goes to the page top.
    /// </summary>
    private static string BackTo(string param, string marketId) =>
        marketId.Length is > 0 and <= 40 && marketId.All(c => char.IsAsciiLetterOrDigit(c) || c == '/')
            ? $"{PagePath}?{param}={Uri.EscapeDataString(marketId)}"
            : PagePath;

    /// <summary>Element id of a market's row ("market-node-1"); the map and the note forms link to it.</summary>
    public static string RowId(string marketId) => "market-" + (marketId ?? "").Replace('/', '-');

    private static (double Lat, double Lon)? ParseLocation(IFormCollection form) =>
        TryParse(form["lat"], out var lat) && TryParse(form["lon"], out var lon) && PythonMarketLoader.IsValidLocation(lat, lon)
            ? (lat, lon)
            : null;

    private static bool TryParse(string? value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && double.IsFinite(result);
}
