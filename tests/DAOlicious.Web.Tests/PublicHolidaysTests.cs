using System.Globalization;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Opening status on and around public holidays: never "open" or a time that may be wrong.</summary>
public sealed class PublicHolidaysTests
{
    private const string Zurich = "Beispielweg 1, 8000 Zürich";
    private const string German = "Beispielweg 1, 79999 Musterstadt";
    private const string Bavarian = "Beispielweg 1, 87999 Musterstadt";
    private const string Saxon = "Beispielweg 1, 01999 Musterstadt";
    private const string Unknown = "";
    private const string MoSa = "Mo-Sa 08:00-20:00";

    [Theory]
    // Friday 25 December 2026, 26 December a Saturday
    [InlineData(German, MoSa, "2026-12-25 10:00", OpeningState.Opens, "2026-12-28 08:00")] // both days are holidays everywhere
    [InlineData(Zurich, MoSa, "2026-12-25 10:00", OpeningState.Closed, null)] // the 26th only in some cantons
    [InlineData(Zurich, MoSa, "2026-12-26 10:00", OpeningState.Unknown, null)]
    [InlineData(Zurich, MoSa, "2026-12-26 22:00", OpeningState.Unknown, null)]
    [InlineData(Unknown, MoSa, "2026-12-25 10:00", OpeningState.Closed, null)] // Christmas in both countries
    // The evening before closes early, nobody knows when.
    [InlineData(German, MoSa, "2026-12-24 10:00", OpeningState.Unknown, null)]
    [InlineData(German, MoSa, "2026-12-24 07:00", OpeningState.Opens, "2026-12-24 08:00")]
    [InlineData(German, MoSa, "2026-12-23 21:00", OpeningState.Opens, "2026-12-24 08:00")]
    // Days that move with Easter (5 April 2026)
    [InlineData(German, MoSa, "2026-04-03 10:00", OpeningState.Opens, "2026-04-04 08:00")] // Good Friday
    [InlineData(Zurich, MoSa, "2026-04-03 10:00", OpeningState.Unknown, null)] // not in every canton
    [InlineData(Zurich, MoSa, "2026-05-14 10:00", OpeningState.Opens, "2026-05-15 08:00")] // Ascension Day
    [InlineData(German, MoSa, "2026-05-25 10:00", OpeningState.Opens, "2026-05-26 08:00")] // Whit Monday
    [InlineData(Saxon, MoSa, "2026-06-04 10:00", OpeningState.Unknown, null)] // Corpus Christi, some states
    [InlineData(Saxon, MoSa, "2026-11-18 10:00", OpeningState.Unknown, null)] // Repentance Day, Saxony
    // The south of Germany is known by its postcodes
    [InlineData(German, MoSa, "2026-06-04 10:00", OpeningState.Opens, "2026-06-05 08:00")]
    [InlineData(German, MoSa, "2026-11-18 10:00", OpeningState.OpenUntil, "2026-11-18 20:00")]
    [InlineData(German, MoSa, "2027-01-06 10:00", OpeningState.Opens, "2027-01-07 08:00")] // Epiphany
    [InlineData(Bavarian, MoSa, "2027-01-06 10:00", OpeningState.Opens, "2027-01-07 08:00")]
    [InlineData(Saxon, MoSa, "2027-01-06 10:00", OpeningState.Unknown, null)]
    [InlineData(German, MoSa, "2026-08-15 10:00", OpeningState.OpenUntil, "2026-08-15 20:00")]
    [InlineData(Bavarian, MoSa, "2026-08-15 10:00", OpeningState.Unknown, null)] // Assumption Day, some towns
    // Each country has its own
    [InlineData(Zurich, MoSa, "2026-10-03 10:00", OpeningState.OpenUntil, "2026-10-03 20:00")]
    [InlineData(German, MoSa, "2026-10-03 10:00", OpeningState.Opens, "2026-10-05 08:00")]
    [InlineData(Zurich, MoSa, "2026-08-01 10:00", OpeningState.Opens, "2026-08-03 08:00")]
    // The fast days of Geneva and Vaud
    [InlineData(Zurich, MoSa, "2026-09-10 10:00", OpeningState.Unknown, null)]
    [InlineData(Zurich, MoSa, "2026-09-21 10:00", OpeningState.Unknown, null)]
    [InlineData(Zurich, MoSa, "2026-09-14 10:00", OpeningState.OpenUntil, "2026-09-14 20:00")]
    // A regional holiday on a day that is closed anyway changes nothing (Sunday, All Saints)
    [InlineData(Zurich, MoSa, "2026-11-01 10:00", OpeningState.Opens, "2026-11-02 08:00")]
    [InlineData(Zurich, "Mo-Sa 08:00-20:00; PH 10:00-16:00", "2026-11-01 10:00", OpeningState.Unknown, null)]
    // What the hours say about holidays counts
    [InlineData(German, "Mo-Su 08:00-20:00", "2026-12-25 10:00", OpeningState.Unknown, null)] // open on Sundays, as at a station
    [InlineData(German, "Mo-Su 08:00-20:00; PH off", "2026-12-25 10:00", OpeningState.Opens, "2026-12-27 08:00")]
    [InlineData(German, "Mo-Sa 08:00-20:00; PH 10:00-16:00", "2026-12-25 12:00", OpeningState.Unknown, null)]
    // A usual day
    [InlineData(Zurich, MoSa, "2026-12-14 10:00", OpeningState.OpenUntil, "2026-12-14 20:00")]
    public void Status_KnowsPublicHolidays_AndStaysSilentWhereUnsure(string address, string hours, string now, OpeningState state, string? at)
    {
        ArgumentNullException.ThrowIfNull(hours);
        var days = hours.StartsWith("Mo-Su", StringComparison.Ordinal) ? 7 : 6;
        var market = new Market("node/1", "demo", "Demo", address, hours, 47.4, 8.5, null,
            Hours: [.. Enumerable.Range(0, days).Select(d => new MarketHours(d, "08:00", "20:00"))], HoursComplete: true);

        var status = OpeningStatus.Of(market, DateTime.Parse(now, CultureInfo.InvariantCulture));

        Assert.Equal(state, status.State);
        if (at is not null)
        {
            Assert.Equal(DateTime.Parse(at, CultureInfo.InvariantCulture), status.At);
        }
    }

    [Theory]
    [InlineData("79539 Lörrach", 47.61, 7.66, HolidayEffect.Shut)]
    [InlineData("67655 Kaiserslautern", 49.44, 7.77, HolidayEffect.Shut)]
    [InlineData("57072 Siegen", 50.87, 8.02, HolidayEffect.Shut)]
    [InlineData("67000 Strasbourg", 48.58, 7.75, HolidayEffect.Doubtful)]
    [InlineData("57000 Metz", 49.12, 6.18, HolidayEffect.Doubtful)]
    [InlineData("22100 Como", 45.81, 9.08, HolidayEffect.Doubtful)]
    public void FiveDigits_AreGermanOnlyInGermany(string town, double lat, double lon, HolidayEffect onUnityDay)
    {
        var market = new Market("node/1", "demo", "Demo", "Beispielweg 1, " + town, MoSa, lat, lon, null,
            Hours: [new(5, "08:00", "20:00")], HoursComplete: true);

        Assert.Equal(onUnityDay, PublicHolidays.EffectOn(market, new DateTime(2026, 10, 3, 0, 0, 0, DateTimeKind.Unspecified)));
    }

    [Theory]
    [InlineData("2027-01-06", true)] // Wednesday, Epiphany
    [InlineData("2027-01-07", false)]
    [InlineData("2026-11-01", false)] // All Saints on a Sunday: closed anyway
    public void Closes_OnlyOnADayItIsUsuallyOpen(string day, bool closes)
    {
        var market = new Market("node/1", "demo", "Demo", German, "", 47.4, 8.5, null);

        Assert.Equal(closes, PublicHolidays.Closes(market, DateOnly.Parse(day, CultureInfo.InvariantCulture)));
        Assert.False(PublicHolidays.Closes(market with { OpeningHours = MoSa, Hours = [new(5, "08:00", "20:00")] }, new DateOnly(2027, 1, 6)));
    }

    [Theory]
    [InlineData("88045 Friedrichshafen", "2028-08-15")] // a Tuesday, kept in parts of Bavaria only
    [InlineData("88045 Friedrichshafen", "2028-08-08")]
    [InlineData("87435 Kempten", "2028-08-15")]
    [InlineData("76133 Karlsruhe", "2026-10-31")] // Reformation Day, other states
    [InlineData("76133 Karlsruhe", "2026-11-18")] // Repentance Day, Saxony
    [InlineData("76133 Karlsruhe", "2027-03-08")]
    public void WithoutHours_ARegionalHolidayClosesNothing(string town, string day)
    {
        var market = new Market("node/1", "demo", "Demo", town, "", 47.4, 8.5, null);

        Assert.False(PublicHolidays.Closes(market, DateOnly.Parse(day, CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void AroundTheClock_StaysOpen_AndAnAustrianPostcodeIsNoSwissOne()
    {
        var always = new Market("node/1", "demo", "Demo", German, "24/7", 47.4, 8.5, null,
            Hours: [.. Enumerable.Range(0, 7).Select(d => new MarketHours(d, "00:00", "24:00"))], HoursComplete: true);
        Assert.Equal(OpeningState.AlwaysOpen, OpeningStatus.Of(always, new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Unspecified)).State);

        var vienna = always with { Address = "Beispielgasse 1, 1010 Wien", Lon = 16.4, OpeningHours = MoSa, Hours = [new(5, "08:00", "20:00")] };
        Assert.Equal(HolidayEffect.Doubtful, PublicHolidays.EffectOn(vienna, new DateTime(2026, 8, 1, 0, 0, 0, DateTimeKind.Unspecified)));
    }
}
