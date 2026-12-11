using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Turns ticks sent by a device into what the walking order is learnt from (ADR 0079): which
/// item, in which department, at which market, and when. The device sends how long ago each
/// line was ticked, so a wrong clock on the phone does not matter and ticks made offline keep
/// their spacing. Runtime path: reads the list and writes the tick log, nothing else.
/// </summary>
public static class ShoppingWalks
{
    /// <summary>Ticks older than this when they arrive are not a trip worth learning from.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    /// <summary>
    /// Records the lines ticked off (<paramref name="ticked"/>: line key and how long ago) and
    /// forgets the last tick of lines set back to open. The market of a line is the one it is
    /// bought at when that is one of the household's markets, else the trip's current market,
    /// else none. Lines no longer on the list or not ticked off now are skipped.
    /// </summary>
    public static void Record(
        ShoppingListStore list, MarketWalkOrderStore walks, IReadOnlySet<string> favourites,
        IReadOnlyCollection<(string Key, TimeSpan Ago)> ticked, IEnumerable<string> unticked, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(favourites);
        ArgumentNullException.ThrowIfNull(ticked);
        walks.Untick(unticked, now);
        if (ticked.Count == 0)
        {
            return;
        }

        var lines = ShoppingList.Merge(list.GetAll()).ToDictionary(l => l.Key, StringComparer.Ordinal);
        var trip = list.TripMarketId() ?? "";
        walks.Record(ticked
            .Where(t => t.Ago >= TimeSpan.Zero && t.Ago <= MaxAge)
            .Select(t => (Line: lines.GetValueOrDefault(t.Key), t.Ago))
            .Where(t => t.Line is { Done: true })
            .Select(t => new WalkTick(
                t.Line!.MarketId is { } market && favourites.Contains(market) ? market : trip,
                t.Line.Key, t.Line.Department, now - t.Ago)));
    }
}
