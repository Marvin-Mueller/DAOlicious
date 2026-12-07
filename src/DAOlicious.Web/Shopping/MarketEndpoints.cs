using System.Globalization;

namespace DAOlicious.Web.Shopping;

/// <summary>Form posts of the markets page: load markets near the browser's location, mark favourites.</summary>
public static class MarketEndpoints
{
    /// <summary>Page of the markets.</summary>
    public const string PagePath = "/einkauf/maerkte";

    /// <summary>Maps the market routes.</summary>
    public static IEndpointRouteBuilder MapMarketEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost($"{PagePath}/laden", async (IFormCollection form, IMarketLoader loader, CancellationToken ct) =>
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
            var result = await loader.LoadAsync(new MarketSearch(lat, lon, radius, fromMap), ct).ConfigureAwait(false);
            return Results.LocalRedirect(result switch
            {
                MarketLoad.Loaded => PagePath,
                MarketLoad.TooSoon => $"{PagePath}?fehler=warten",
                MarketLoad.Failed or _ => $"{PagePath}?fehler=laden",
            });
        });

        _ = app.MapPost($"{PagePath}/favorit", (IFormCollection form, MarketStore markets) =>
        {
            markets.ToggleFavourite(form["id"].ToString());
            return Results.LocalRedirect(form["zurueck"] == ShoppingEndpoints.PagePath ? ShoppingEndpoints.PagePath : PagePath);
        });

        return app;
    }

    private static (double Lat, double Lon)? ParseLocation(IFormCollection form) =>
        TryParse(form["lat"], out var lat) && TryParse(form["lon"], out var lon) && PythonMarketLoader.IsValidLocation(lat, lon)
            ? (lat, lon)
            : null;

    private static bool TryParse(string? value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && double.IsFinite(result);
}
