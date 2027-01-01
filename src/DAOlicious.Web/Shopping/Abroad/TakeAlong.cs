using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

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

    /// <summary>The word for one of them.</summary>
    public static string Name(string item, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return item switch
        {
            Slips => t["Shopping.Slips.Take.Slips"],
            Id => t["Shopping.Slips.Take.Id"],
            _ => t["Shopping.Slips.Take.Bag"],
        };
    }

    /// <summary>"Take along", or that it is for tomorrow.</summary>
    public static string Label(DateOnly day, DateOnly today, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return day > today ? t["Shopping.Slips.Take.Tomorrow"] : t["Shopping.Slips.Take"];
    }

    private static readonly HashSet<string> Cold = [with(StringComparer.Ordinal), "meat-fish", "dairy", "chilled", "frozen"];

    /// <summary>What to pack for a list: the cool bag only when something on it must stay cold.</summary>
    public static IReadOnlyList<string> For(IEnumerable<ShoppingEntry> entries) =>
        [.. All.Where(item => item != CoolBag || entries.Any(e => !e.Done && e.Department is { } d && Cold.Contains(d)))];

    /// <summary>
    /// From when on a tick still counts: the start of the day before today. Packing on the morning before the trip
    /// counts like packing in the evening, and nothing older is taken for a later trip.
    /// </summary>
    public static DateTimeOffset Since(AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(audiences);
        return audiences.FromLocal(audiences.Today().AddDays(-1).ToDateTime(TimeOnly.MinValue));
    }

    /// <summary>What is packed and still counts.</summary>
    public static IReadOnlyList<string> Packed(BorderTrip trip, DateTimeOffset? since)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return trip.Packed is { } packed && !(trip.PackedAt < since) ? packed : [];
    }
}
