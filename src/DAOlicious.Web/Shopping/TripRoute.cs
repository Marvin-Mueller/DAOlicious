using System.Globalization;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The route through the markets of one trip (48d, docs/features/multi-market-trip.md): an order
/// that reaches every market while it is open, and one maps link with all stops. Plain
/// comparisons of the stored opening intervals and coordinates, no network (ADR 0001).
/// </summary>
public static class TripRoute
{
    /// <summary>
    /// The trip's markets in the order to walk them: open ones first, the one closing soonest
    /// leading (open around the clock last among them); then those with unknown hours; then
    /// closed ones by when they open. Markets with the same rank keep their current order,
    /// except that the nearest to the market before goes next (markets without a place on
    /// the map come after those with one). Stable: an order that already fits stays as it is.
    /// </summary>
    /// <param name="stops">The trip's markets, current first.</param>
    /// <param name="now">Local time in the household's zone.</param>
    public static IReadOnlyList<Market> Order(IReadOnlyList<Market> stops, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var ranked = stops
            .Select((m, i) => (Market: m, Index: i, Key: Key(OpeningStatus.Of(m.Hours, m.HoursComplete, now))))
            .OrderBy(x => x.Key.Rank).ThenBy(x => x.Key.At).ThenBy(x => x.Index)
            .ToList();

        var result = new List<Market>(stops.Count);
        foreach (var group in ranked.GroupBy(x => x.Key))
        {
            var left = group.Select(x => x.Market).ToList();
            while (left.Count > 0)
            {
                var next = Nearest(result.Count > 0 ? result[^1] : null, left);
                result.Add(next);
                _ = left.Remove(next);
            }
        }

        return result;
    }

    /// <summary>
    /// Whether <see cref="Order"/> would change the trip (then the card offers it). Only when at
    /// least one stop has known hours: without any, the order would follow distance alone, which
    /// the label "Nach Öffnungszeiten ordnen" does not promise.
    /// </summary>
    public static bool Reorders(IReadOnlyList<Market> stops, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(stops);
        return stops.Any(m => OpeningStatus.Of(m.Hours, m.HoursComplete, now).State != OpeningState.Unknown)
            && !Order(stops, now).Select(m => m.Id).SequenceEqual(stops.Select(m => m.Id), StringComparer.Ordinal);
    }

    /// <summary>
    /// One Apple Maps link with every stop in order, from where the person is now (unified maps
    /// URL, iOS 18.4 and later: repeated <c>waypoint</c>, the last market as <c>destination</c>);
    /// null with fewer than two stops, where the market's own "Weg" link is enough.
    /// </summary>
    public static Uri? MapsUrl(IReadOnlyList<Market> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Count < 2)
        {
            return null;
        }

        var waypoints = stops.Take(stops.Count - 1).Select(m => "&waypoint=" + Uri.EscapeDataString(Place(m)));
        return new Uri($"https://maps.apple.com/directions?destination={Uri.EscapeDataString(Place(stops[^1]))}{string.Concat(waypoints)}");
    }

    /// <summary>Where the maps app should go: the coordinates when the market has a place, else its address or name.</summary>
    public static string Place(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        var written = market.Address.Length > 0 ? market.Address : market.Name;
        return OwnMarket.HasPlace(market) ? string.Create(CultureInfo.InvariantCulture, $"{market.Lat},{market.Lon}") : written;
    }

    /// <summary>Open (closing soonest first) before unknown before closed (opening soonest first).</summary>
    private static (int Rank, DateTime At) Key(OpeningStatus status) => status.State switch
    {
        OpeningState.OpenUntil or OpeningState.ClosingSoon => (0, status.At),
        OpeningState.AlwaysOpen => (0, DateTime.MaxValue),
        OpeningState.Opens => (2, status.At),
        OpeningState.Closed => (2, DateTime.MaxValue),
        OpeningState.Unknown => (1, DateTime.MaxValue),
        _ => (1, DateTime.MaxValue),
    };

    private static Market Nearest(Market? from, List<Market> candidates)
    {
        if (from is null || !OwnMarket.HasPlace(from))
        {
            return candidates[0];
        }

        var placed = candidates.Where(OwnMarket.HasPlace).ToList();
        return placed.Count == 0 ? candidates[0] : placed.MinBy(m => Distance(from, m))!;
    }

    /// <summary>Squared equirectangular distance: enough to compare markets a few kilometres apart.</summary>
    private static double Distance(Market a, Market b)
    {
        var x = (b.Lon - a.Lon) * Math.Cos((a.Lat + b.Lat) * Math.PI / 360);
        var y = b.Lat - a.Lat;
        return (x * x) + (y * y);
    }
}
