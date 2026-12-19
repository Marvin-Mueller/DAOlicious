namespace DAOlicious.Web.Recipes;

/// <summary>
/// The month the seasonal marks test (ADR 0039): today in the household's time zone, the same
/// zone the "Today for" choice uses. <c>Daolicious:SeasonMonth</c> (1 to 12) fixes it for demos
/// and end-to-end tests, so screenshots and specs do not depend on the calendar. Holds no
/// household data, so one instance serves every household.
/// </summary>
public sealed class SeasonMonth(TimeProvider time, TimeZoneInfo zone, IConfiguration configuration) : ISeasonMonth
{
    private readonly int? _fixed = int.TryParse(configuration["Daolicious:SeasonMonth"], out var m) && m is >= 1 and <= 12 ? m : null;

    /// <summary>The month to test, 1 to 12.</summary>
    public int Current => _fixed ?? TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).Month;
}
