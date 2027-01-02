using System.Text.RegularExpressions;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Shopping;

/// <summary>What a date means for a market whose stored hours only know weekdays.</summary>
public enum HolidayEffect
{
    /// <summary>A day like any other.</summary>
    None = 0,

    /// <summary>Closed: a holiday everywhere in the country, kept like a Sunday.</summary>
    Shut = 1,

    /// <summary>A holiday in some regions, or one with hours of its own: nobody can tell from here.</summary>
    Doubtful = 2,

    /// <summary>Opens as usual, but closes earlier than on other days (24 and 31 December).</summary>
    ShortDay = 3,
}

/// <summary>
/// Public holidays in Switzerland and Germany, computed without data or network. The law treats them
/// like Sundays, so a market closed on Sundays is closed on them. Which regional ones apply is known for the
/// south of Germany only, by the postcode; elsewhere the opening status says nothing rather than something wrong.
/// </summary>
public static partial class PublicHolidays
{
    private const int Sunday = 6;
    private static readonly HashSet<(int Month, int Day)> SwissEverywhere = [(1, 1), (8, 1), (12, 25)];
    private static readonly HashSet<(int Month, int Day)> SwissSomewhere =
        [(1, 2), (1, 6), (3, 1), (3, 19), (5, 1), (6, 23), (6, 29), (8, 15), (9, 25), (11, 1), (12, 8), (12, 26)];

    private static readonly HashSet<(int Month, int Day)> GermanEverywhere = [(1, 1), (5, 1), (10, 3), (12, 25), (12, 26)];
    private static readonly HashSet<(int Month, int Day)> GermanSomewhere = [(1, 6), (3, 8), (8, 8), (8, 15), (9, 20), (10, 31), (11, 1)];

    /// <summary>What <paramref name="date"/> means for the market's opening hours.</summary>
    public static HolidayEffect EffectOn(Market market, DateTime date)
    {
        ArgumentNullException.ThrowIfNull(market);
        var (everywhere, somewhere) = On(market, date);
        if (!everywhere && !somewhere)
        {
            return (date.Month, date.Day) is (12, 24 or 31) ? HolidayEffect.ShortDay : HolidayEffect.None;
        }

        // On a day without usual hours it makes no difference whether this region keeps the holiday.
        var closedAnyway = market.Hours?.Any(h => h.Day == ((int)date.DayOfWeek + 6) % 7) != true;
        return KeepsHolidays(market) && (everywhere || closedAnyway) ? HolidayEffect.Shut : HolidayEffect.Doubtful;
    }

    /// <summary>
    /// Closed for a holiday on a day the market is usually open. Only for a day that holds everywhere around the
    /// market: without stored hours, a merely regional one says nothing.
    /// </summary>
    public static bool Closes(Market market, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(market);
        var date = day.ToDateTime(TimeOnly.MinValue);
        var usuallyOpen = market.Hours is { Count: > 0 } hours
            ? hours.Any(h => h.Day == ((int)date.DayOfWeek + 6) % 7)
            : date.DayOfWeek != DayOfWeek.Sunday;
        return usuallyOpen && On(market, date).Everywhere && KeepsHolidays(market);
    }

    private static bool KeepsHolidays(Market market)
    {
        var rule = HolidayRule().Match(market.OpeningHours);
        return rule.Success
            ? rule.Value.Contains("off", StringComparison.Ordinal) || rule.Value.Contains("closed", StringComparison.Ordinal)
            : market.Hours?.Any(h => h.Day == Sunday) != true;
    }

    /// <summary>
    /// Baden-Württemberg and Bavaria share Epiphany, Corpus Christi and All Saints
    /// (im.baden-wuerttemberg.de/de/service/feiertage, BayFTG Art. 1). The August days
    /// hold in parts of Bavaria only, so they stay doubtful from 80 to 95; 88 and 89 lie in both states.
    /// Postcodes that cross into a third state are left out.
    /// </summary>
    private static (bool Everywhere, bool Somewhere)? SouthernGermany(string? postcode, DateTime date, bool corpusChristi)
    {
        if (postcode is not { Length: 5 })
        {
            return null;
        }

        var bavaria = string.CompareOrdinal(postcode, "80") >= 0 && string.CompareOrdinal(postcode, "96") < 0;
        return bavaria || postcode[..2] is "70" or "71" or "72" or "73" or "75" or "77" or "78" or "79"
            ? (corpusChristi || (date.Month, date.Day) is (1, 6) or (11, 1), bavaria && (date.Month, date.Day) is (8, 8 or 15))
            : null;
    }

    private static (bool Everywhere, bool Somewhere) On(Market market, DateTime date)
    {
        var day = (date.Month, date.Day);
        var fromEaster = (date.Date - Easter(date.Year)).Days;
        var ascension = fromEaster == 39;
        var easterDays = fromEaster is -2 or 1 or 50; // Good Friday, Easter Monday, Whit Monday
        var corpusChristi = fromEaster == 60;
        // The Wednesday before 23 November, a holiday in Saxony.
        var repentance = date is { Month: 11, Day: >= 16 and <= 22, DayOfWeek: DayOfWeek.Wednesday };
        // The Thursday after the first Sunday of September in Geneva, the Monday after the third one in Vaud.
        var fast = date is { Month: 9, Day: >= 5 and <= 11, DayOfWeek: DayOfWeek.Thursday } or { Month: 9, Day: >= 16 and <= 22, DayOfWeek: DayOfWeek.Monday };
        // The first Thursday of April in Glarus, a week later when that is in Holy Week.
        var naefels = date is { Month: 4, Day: <= 14, DayOfWeek: DayOfWeek.Thursday };
        var swiss = (SwissEverywhere.Contains(day) || ascension, SwissSomewhere.Contains(day) || easterDays || corpusChristi || fast || naefels);
        var german = (GermanEverywhere.Contains(day) || ascension || easterDays, GermanSomewhere.Contains(day) || corpusChristi || repentance);
        var country = MarketCountry.Of(market);
        if (country == MarketCountry.Germany && SouthernGermany(MarketCountry.PostcodeOf(market), date, corpusChristi) is { } south)
        {
            return (german.Item1 || south.Everywhere, south.Somewhere);
        }

        return country switch
        {
            MarketCountry.Switzerland => swiss,
            MarketCountry.Germany => german,
            _ => (swiss.Item1 && german.Item1, swiss.Item1 || swiss.Item2 || german.Item1 || german.Item2),
        };
    }

    /// <summary>Easter Sunday by Gauss' rule in the form of Meeus, for the Gregorian calendar.</summary>
    private static DateTime Easter(int year)
    {
        var a = year % 19;
        var (b, c) = Math.DivRem(year, 100);
        var (d, e) = Math.DivRem(b, 4);
        var g = ((8 * b) + 13) / 25;
        var h = ((19 * a) + b - d - g + 15) % 30;
        var (i, k) = Math.DivRem(c, 4);
        var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        var m = (a + (11 * h) + (22 * l)) / 451;
        var (month, day) = Math.DivRem(h + l - (7 * m) + 114, 31);
        return new DateTime(year, month, day + 1, 0, 0, 0, DateTimeKind.Unspecified);
    }

    [GeneratedRegex(@"\bPH\b[^;]*", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex HolidayRule();
}
