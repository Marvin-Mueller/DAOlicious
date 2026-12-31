using DAOlicious.Web.Household;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Looks every minute whether a household's trip is over (<see cref="TripPutAway"/>). The times of
/// the ticks are stored, so nothing is missed while the machine sleeps.
/// </summary>
public sealed class TripWatch(HouseholdRegistry households, TimeZoneInfo zone, TimeProvider time, ILogger<TripWatch> logger)
    : HouseholdRounds(households, time, TimeSpan.FromMinutes(1), logger)
{
    /// <inheritdoc />
    protected override void Run(HouseholdStores household, DateTimeOffset now) =>
        _ = TripPutAway.Run(household, now, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime));
}
