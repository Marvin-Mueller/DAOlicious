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
    /// unknown, then closed ones. Within each group the usual markets lead, most trips first, then
    /// the market of the last trip ("same market again"), then the nearest (markets without a
    /// distance after those with one), then by name.
    /// </summary>
    /// <param name="markets">The household's markets.</param>
    /// <param name="now">Local time in the household's zone.</param>
    /// <param name="lastMarketId">Market of the last trip, if any.</param>
    /// <param name="tripDays">Trips per market id (<see cref="MarketWalkOrderStore.TripDays"/>).</param>
    public static IReadOnlyList<Market> Order(
        IEnumerable<Market> markets, DateTime now, string? lastMarketId = null, IReadOnlyDictionary<string, int>? tripDays = null) =>
        [.. markets
            .Select(m => (Market: m, Rank: Rank(OpeningStatus.Of(m, now).State)))
            .OrderBy(x => x.Rank)
            .ThenByDescending(x => Trips(x.Market, tripDays) is >= UsualTrips and var trips ? trips : 0)
            .ThenBy(x => x.Market.Id == lastMarketId ? 0 : 1)
            .ThenBy(x => x.Market.DistanceM ?? int.MaxValue)
            .ThenBy(x => x.Market.Name, StringComparer.CurrentCulture)
            .Select(x => x.Market)];

    /// <summary>So many trips make a market one of the household's usual ones.</summary>
    public const int UsualTrips = 3;

    /// <summary>The market the household shops at most; null without <see cref="UsualTrips"/> trips or when two are level.</summary>
    public static Market? Usual(IEnumerable<Market> markets, IReadOnlyDictionary<string, int>? tripDays)
    {
        var most = markets.OrderByDescending(m => Trips(m, tripDays)).Take(2).ToList();
        return most.Count > 0 && Trips(most[0], tripDays) >= UsualTrips
            && (most.Count == 1 || Trips(most[1], tripDays) < Trips(most[0], tripDays)) ? most[0] : null;
    }

    private static int Trips(Market market, IReadOnlyDictionary<string, int>? tripDays) => tripDays?.GetValueOrDefault(market.Id) ?? 0;

    /// <summary>Most markets suggested from the chain choice.</summary>
    public const int MaxSuggested = 3;

    /// <summary>
    /// Without favourites: the nearby markets of the chains chosen on this device (open and
    /// near ones first, at most <see cref="MaxSuggested"/>), so a trip can start right away.
    /// Empty when the household has favourites, nothing was searched or no chosen chain is
    /// among the nearby markets.
    /// </summary>
    /// <param name="favourites">The household's markets.</param>
    /// <param name="nearby">The markets of the last search, if any.</param>
    /// <param name="chosenChains">The chains chosen on this device (<see cref="MarketChains.Parse"/>).</param>
    /// <param name="now">Local time in the household's zone.</param>
    public static IReadOnlyList<Market> Suggested(
        IReadOnlyCollection<Market> favourites, IReadOnlyList<Market>? nearby, IReadOnlySet<string> chosenChains, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(favourites);
        ArgumentNullException.ThrowIfNull(chosenChains);
        if (favourites.Count > 0 || nearby is not { Count: > 0 })
        {
            return [];
        }

        var active = MarketChains.Active(chosenChains, MarketChains.Available(nearby));
        return active.Count == 0 ? [] : [.. Order(MarketChains.Filter(nearby, active), now).Take(MaxSuggested)];
    }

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
