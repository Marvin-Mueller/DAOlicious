namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Where are you shopping?" on the shopping list: the household's markets in the order
/// that helps right now, and the one chosen for this trip. Plain comparisons of stored
/// data (opening intervals from the ingest, distances), no network.
/// </summary>
public static class MarketTrip
{
    /// <summary>
    /// Favourites for the shopping list: open ones first, then those whose hours are
    /// unknown, then closed ones; within each group the nearest first (markets without a
    /// distance after those with one), then by name. The market of the last trip leads its
    /// group ("same market again"), but an open one still comes before it while it is closed.
    /// </summary>
    /// <param name="markets">The household's markets.</param>
    /// <param name="now">Local time in the household's zone.</param>
    /// <param name="lastMarketId">Market of the last trip, if any.</param>
    public static IReadOnlyList<Market> Order(IEnumerable<Market> markets, DateTime now, string? lastMarketId = null) =>
        [.. markets
            .Select(m => (Market: m, Rank: Rank(OpeningStatus.Of(m.Hours, m.HoursComplete, now).State)))
            .OrderBy(x => x.Rank)
            .ThenBy(x => x.Market.Id == lastMarketId ? 0 : 1)
            .ThenBy(x => x.Market.DistanceM ?? int.MaxValue)
            .ThenBy(x => x.Market.Name, StringComparer.CurrentCulture)
            .Select(x => x.Market)];

    /// <summary>
    /// The market chosen for this trip among the household's markets; null when none is
    /// chosen or the chosen one is no longer a favourite.
    /// </summary>
    public static Market? Chosen(IEnumerable<Market> markets, string? tripMarketId) =>
        tripMarketId is null ? null : markets.FirstOrDefault(m => m.Id == tripMarketId);

    private static int Rank(OpeningState state) => state switch
    {
        OpeningState.AlwaysOpen or OpeningState.OpenUntil or OpeningState.ClosingSoon => 0,
        OpeningState.Unknown => 1,
        OpeningState.Opens or OpeningState.Closed => 2,
        _ => 1,
    };
}
