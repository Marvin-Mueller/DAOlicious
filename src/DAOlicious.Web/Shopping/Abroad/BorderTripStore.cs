using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>Who comes along across the border, and whether the household wants to see the allowances at all.</summary>
/// <param name="Persons">Ids of the household's people who come along.</param>
/// <param name="Others">Further people without a profile.</param>
/// <param name="ChosenAt">When that was chosen; null = never.</param>
/// <param name="Hidden">The household does not want to see the allowances.</param>
/// <param name="Packed">What lies ready to take along (keys of <see cref="TakeAlong"/>).</param>
/// <param name="PackedAt">When something was last packed; from before the running trip it no longer counts.</param>
/// <param name="NoCar">The household does not drive there, so the way costs nothing.</param>
public sealed record BorderTrip(
    IReadOnlyList<string> Persons, int Others = 0, DateTimeOffset? ChosenAt = null, bool Hidden = false,
    IReadOnlyList<string>? Packed = null, DateTimeOffset? PackedAt = null, bool NoCar = false)
{
    /// <summary>Nothing chosen yet.</summary>
    public static BorderTrip None { get; } = new([]);
}

/// <summary>
/// The household's trip across the border in <c>border-trip.json</c>: one record, remembered for the
/// next trip. Changes run under the household's gate (ADR 0027).
/// </summary>
public sealed class BorderTripStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "border-trip.json";

    /// <summary>Most further people (a minibus full).</summary>
    public const int MaxOthers = 8;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<BorderTrip> _file = household.ListFile<BorderTrip>(FileName);

    /// <summary>The stored trip (nobody chosen when nothing is stored).</summary>
    public BorderTrip Get()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Remembers who comes along.</summary>
    public void Choose(IEnumerable<string> persons, int others, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(persons);
        lock (_gate)
        {
            _file.Save([Load() with { Persons = [.. persons.Distinct(StringComparer.Ordinal)], Others = Math.Clamp(others, 0, MaxOthers), ChosenAt = at }]);
        }
    }

    /// <summary>Ticks off something to take along, or takes the tick back.</summary>
    /// <param name="item">Key of <see cref="TakeAlong"/>; anything else is ignored.</param>
    /// <param name="packed">Whether it is packed.</param>
    /// <param name="since">When the running trip began; ticks from before are gone.</param>
    /// <param name="at">Now.</param>
    public void Pack(string? item, bool packed, DateTimeOffset? since, DateTimeOffset at)
    {
        if (item is null || !TakeAlong.All.Contains(item, StringComparer.Ordinal))
        {
            return;
        }

        lock (_gate)
        {
            var trip = Load();
            var kept = TakeAlong.Packed(trip, since).Where(p => p != item);
            _file.Save([trip with { Packed = packed ? [.. kept, item] : [.. kept], PackedAt = at }]);
        }
    }

    /// <summary>Remembers whether the household drives there.</summary>
    public void Drive(bool byCar)
    {
        lock (_gate)
        {
            _file.Save([Load() with { NoCar = !byCar }]);
        }
    }

    /// <summary>Hides the allowances, or shows them again.</summary>
    public void Hide(bool hidden)
    {
        lock (_gate)
        {
            _file.Save([Load() with { Hidden = hidden }]);
        }
    }

    private BorderTrip Load() => _file.Load(t => t is { Persons: not null })?.FirstOrDefault() ?? BorderTrip.None;
}
