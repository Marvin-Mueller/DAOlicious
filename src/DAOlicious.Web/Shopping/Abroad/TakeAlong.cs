using DAOlicious.Data;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>What must come along when slips are to be redeemed: in the shop it is too late to think of it.</summary>
public static class TakeAlong
{
    /// <summary>The stamped slips.</summary>
    public const string Slips = "slips";

    /// <summary>A passport or identity card: the shop checks where the customer lives.</summary>
    public const string Id = "id";

    /// <summary>A cool bag for the way home.</summary>
    public const string CoolBag = "bag";

    /// <summary>Every key.</summary>
    public static IReadOnlyList<string> All { get; } = [Slips, Id, CoolBag];

    private static readonly HashSet<string> Cold = [with(StringComparer.Ordinal), "meat-fish", "dairy", "chilled", "frozen"];

    /// <summary>What to pack for a list: the cool bag only when something on it must stay cold.</summary>
    public static IReadOnlyList<string> For(IEnumerable<ShoppingEntry> entries) =>
        [.. All.Where(item => item != CoolBag || entries.Any(e => !e.Done && e.Department is { } d && Cold.Contains(d)))];

    /// <summary>
    /// From when on a tick still counts: since the trip began, and for a market that simply stays chosen
    /// at most since the evening before.
    /// </summary>
    public static DateTimeOffset Since(DateTimeOffset? tripStarted, DateTimeOffset now) =>
        tripStarted is { } start && start > now.AddHours(-36) ? start : now.AddHours(-36);

    /// <summary>What is packed for the running trip.</summary>
    public static IReadOnlyList<string> Packed(BorderTrip trip, DateTimeOffset? since)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return trip.Packed is { } packed && !(trip.PackedAt < since) ? packed : [];
    }
}
