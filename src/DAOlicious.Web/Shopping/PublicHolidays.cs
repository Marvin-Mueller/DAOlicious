using System.Text.RegularExpressions;
using DAOlicious.Web.Recipes;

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
/// like Sundays, so a market closed on Sundays is closed on them. Which regional ones apply is not
/// known from an address: then the opening status says nothing rather than something wrong.
/// </summary>
public static partial class PublicHolidays
{
    private const int Sunday = 6;
    private static readonly HashSet<(int Month, int Day)> SwissEverywhere = [(1, 1), (8, 1), (12, 25)];
    private static readonly HashSet<(int Month, int Day)> SwissSomewhere =
        [(1, 2), (1, 6), (3, 1), (3, 19), (5, 1), (6, 23), (6, 29), (8, 15), (9, 25), (11, 1), (12, 8), (12, 26)];

    private static readonly HashSet<(int Month, int Day)> GermanEverywhere = [(1, 1), (5, 1), (10, 3), (12, 25), (12, 26)];
    private static readonly HashSet<(int Month, int Day)> GermanSomewhere = [(1, 6), (3, 8), (8, 8), (8, 15), (9, 20), (10, 31), (11, 1)];

    private enum Country
    {
        Unknown = 0,
        Switzerland = 1,
        Germany = 2,
    }

    /// <summary>What <paramref name="date"/> means for the market's opening hours.</summary>
    public static HolidayEffect EffectOn(Market market, DateTime date)
    {
        ArgumentNullException.ThrowIfNull(market);
        var (everywhere, somewhere) = On(CountryOf(market), date);
        if (!everywhere && !somewhere)
        {
            return (date.Month, date.Day) is (12, 24 or 31) ? HolidayEffect.ShortDay : HolidayEffect.None;
        }

        var rule = HolidayRule().Match(market.OpeningHours);
        var closedThen = rule.Success
            ? rule.Value.Contains("off", StringComparison.Ordinal) || rule.Value.Contains("closed", StringComparison.Ordinal)
            : market.Hours?.Any(h => h.Day == Sunday) != true;
        // On a day without usual hours it makes no difference whether this region keeps the holiday.
        var closedAnyway = market.Hours?.Any(h => h.Day == ((int)date.DayOfWeek + 6) % 7) != true;
        return closedThen && (everywhere || closedAnyway) ? HolidayEffect.Shut : HolidayEffect.Doubtful;
    }

    private static (bool Everywhere, bool Somewhere) On(Country country, DateTime date)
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
        return country switch
        {
            Country.Switzerland => swiss,
            Country.Germany => german,
            Country.Unknown or _ => (swiss.Item1 && german.Item1, swiss.Item1 || swiss.Item2 || german.Item1 || german.Item2),
        };
    }

    /// <summary>
    /// By the postcode ("Beispielweg 1, 8000 Zürich"): four digits in Switzerland, five in Germany.
    /// Austria has four too, further east; France and Italy have five.
    /// </summary>
    private static Country CountryOf(Market market) => Postcode().Match(market.Address) switch
    {
        { Success: false } => Country.Unknown,
        { Groups: [_, { Length: 5 } code, ..] } => InGermany(code.Value, market) ? Country.Germany : Country.Unknown,
        _ when market.Lon < 9.53 => Country.Switzerland,
        _ => Country.Unknown,
    };

    /// <summary>
    /// Along the French border places and postcodes of both countries lie side by side; there the
    /// first two digits tell them apart, except 67 and 68, which are Alsace in the south and the
    /// Palatinate further north.
    /// </summary>
    private static bool InGermany(string code, Market market) =>
        market is { Lat: >= 47.27, Lon: >= 5.87 and <= 15.05 }
        && (market.Lat >= 49.5 || market.Lon >= 8.25
            || code[..2] is "66" or "69" or "76" or "77" or "78" or "79"
            || (code[..2] is "67" or "68" && market.Lat >= 49.1));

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

    [GeneratedRegex(@"(?:^|, )(\d{4,5}) \p{L}", RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex Postcode();
}
