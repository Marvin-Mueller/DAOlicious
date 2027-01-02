using System.Text.RegularExpressions;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// Which country a market is in, worked out from what is stored (chain, postcode, place on the
/// map), so nobody has to say it. Null when unsure: then nothing about borders is shown.
/// Covers Switzerland and its neighbours. Pure, no network.
/// </summary>
public static partial class MarketCountry
{
    /// <summary>Switzerland, the one home country with rules so far.</summary>
    public const string Switzerland = "CH";

    /// <summary>Germany.</summary>
    public const string Germany = "DE";

    /// <summary>ISO code of the market's country, or null when unsure.</summary>
    public static string? Of(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        // The place says it for sure; a chain can open shops on the other side too.
        var code = PostcodeOf(market);
        return (code is not null && (market.Lat != 0 || market.Lon != 0) ? OfPostcode(code, market.Lat, market.Lon) : null)
            ?? BorderRules.Default.Chains.GetValueOrDefault(market.Chain);
    }

    /// <summary>The postcode in the market's address, or null.</summary>
    internal static string? PostcodeOf(Market market) =>
        Postcode().Match(market.Address ?? "") is { Success: true } code ? code.Value : null;

    /// <summary>What is paid with there, or null when the country is unsure.</summary>
    public static string? Currency(Market market) => Of(market) switch
    {
        null => null,
        Switzerland => "CHF",
        _ => "EUR",
    };

    /// <summary>
    /// The household's country: Switzerland for a Swiss app language, or when at least as many
    /// favourite markets are there as abroad. Null when nothing points to a country with rules.
    /// </summary>
    public static string? Home(UiLanguage language, IEnumerable<Market> favourites)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(favourites);
        var countries = favourites.Select(Of).OfType<string>().ToList();
        var swiss = countries.Count(c => c == Switzerland);
        return language.CultureName == UiLanguage.SwissGerman.CultureName || (swiss > 0 && swiss * 2 >= countries.Count)
            ? Switzerland
            : null;
    }

    /// <summary>
    /// Four digits are Swiss or Austrian, five German, French or Italian. The place decides, since
    /// German postcodes along the Rhine (79xxx) look like French ones and 6700 to 6999 is Vorarlberg and
    /// Ticino. A shop without a place on the map stays unknown.
    /// </summary>
    private static string? OfPostcode(string code, double lat, double lon) => code.Length switch
    {
        4 when lat >= 47.9 && lon < 9.5 => null, // Luxembourg, Belgium, the Netherlands
        4 when lon < 9.5 => Switzerland,
        4 when lon >= 10.5 => "AT",
        4 when code[0] == '6' && string.CompareOrdinal(code, "6700") >= 0 => "AT",
        4 when code[0] is '7' or '9' => Switzerland,
        5 when (lat >= 47.4 && lon >= 8.3) || (lon >= 7.5 && string.CompareOrdinal(code, "76000") >= 0 && string.CompareOrdinal(code, "80000") < 0) => "DE",
        // 67 and 68 are Alsace in the south and the Palatinate further north.
        5 when lat >= 49.1 && lon >= 6.5 && code[..2] is "66" or "67" or "68" => "DE",
        5 when lat < 46.7 && lon > 7.04 => "IT",
        // North of Alsace the border runs further west: the Saar and the Rhineland are German.
        5 when lat >= 49.5 && lon >= 5.85 => "DE",
        5 when lon < 8.3 && (lat < 49.1 || lon < 6.5) => "FR",
        _ => null,
    };

    /// <summary>The code in front of the place ("79761 Waldshut", "D-79761 Waldshut"), not a house number at the end.</summary>
    [GeneratedRegex(@"(?<=(?<!\p{L})(?:D|DE|CH|A|AT|F|FR|I|IT)-|(?<![\d\p{L}-]))\d{4,5}(?=\s+\p{L})")]
    private static partial Regex Postcode();
}
