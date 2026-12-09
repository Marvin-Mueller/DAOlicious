using System.Security.Cryptography;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// A shop the household adds by hand because the chain search does not find it (wish 48f):
/// an Asian shop, a farm shop, a health-food store. It is a favourite like any other, with an
/// id of its own (<c>own/…</c>) in the same id space, so the trip, the line markets (48b),
/// notes and prices treat it the same. Its place comes from a tap on the map or stays unknown;
/// the address is what the person typed (no geocoding: the runtime has no network). Pure, no I/O.
/// </summary>
public static class OwnMarket
{
    /// <summary>Chain key of own shops (no chain: no own-brand lines, no chain chip).</summary>
    public const string Chain = "own";

    /// <summary>Prefix of own shops' ids.</summary>
    public const string IdPrefix = "own/";

    /// <summary>Longest name kept.</summary>
    public const int MaxName = 60;

    /// <summary>Longest address kept.</summary>
    public const int MaxAddress = 100;

    /// <summary>Most own shops per household (the list stays short to scan).</summary>
    public const int MaxPerHousehold = 20;

    /// <summary>Whether a market is one the household added by hand.</summary>
    public static bool IsOwn(Market market) => market?.Id.StartsWith(IdPrefix, StringComparison.Ordinal) == true;

    /// <summary>Whether the market has a place on the map (own shops added by address only have none).</summary>
    public static bool HasPlace(Market market) => market is not null && (market.Lat != 0 || market.Lon != 0);

    /// <summary>
    /// The new shop from the form, or null when the name is missing. Texts are trimmed and cut
    /// to their maximum; an unknown kind becomes a supermarket; a place only when both
    /// coordinates are valid, else none (0, 0).
    /// </summary>
    public static Market? Create(string? name, string? address, string? kind, double? lat, double? lon)
    {
        var cleanName = Clean(name, MaxName);
        if (cleanName.Length == 0)
        {
            return null;
        }

        var placed = lat is { } la && lon is { } lo && double.IsFinite(la) && double.IsFinite(lo)
            && la is >= -90 and <= 90 && lo is >= -180 and <= 180 && (la != 0 || lo != 0);
        return new Market(
            Id: IdPrefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(5)),
            Chain: Chain,
            Name: cleanName,
            Address: Clean(address, MaxAddress),
            OpeningHours: "",
            Lat: placed ? Math.Round(lat!.Value, 5) : 0,
            Lon: placed ? Math.Round(lon!.Value, 5) : 0,
            DistanceM: null,
            Kind: kind is not null && MarketKinds.Order.Contains(kind) ? kind : MarketKinds.Supermarket);
    }

    /// <summary>One line, no control characters, at most <paramref name="max"/> characters.</summary>
    private static string Clean(string? text, int max)
    {
        var line = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string([.. w.Where(c => !char.IsControl(c))])).Where(w => w.Length > 0));
        return line.Length <= max ? line : line[..max].TrimEnd();
    }
}
