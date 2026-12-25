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

    /// <summary>ISO code of the market's country, or null when unsure.</summary>
    public static string? Of(Market market)
    {
        ArgumentNullException.ThrowIfNull(market);
        if (BorderRules.Default.Chains.TryGetValue(market.Chain, out var country))
        {
            return country;
        }

        var code = Postcode().Match(market.Address ?? "");
        return code.Success ? OfPostcode(code.Value, market.Lat, market.Lon) : null;
    }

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
    /// German postcodes along the Rhine (79xxx) look like French ones, and own shops may have no place.
    /// </summary>
    private static string? OfPostcode(string code, double lat, double lon)
    {
        var placed = lat != 0 || lon != 0;
        return (code.Length, placed) switch
        {
            (4, true) when lon < 9.5 => Switzerland,
            (4, true) when lon >= 10.5 => "AT",
            (4, _) when code[0] == '6' && string.CompareOrdinal(code, "6700") >= 0 => "AT",
            (4, _) when code[0] is '7' or '9' && placed => Switzerland,
            (5, true) when (lat >= 47.4 && lon >= 8.3) || (lon >= 7.5 && string.CompareOrdinal(code, "76000") >= 0 && string.CompareOrdinal(code, "80000") < 0) => "DE",
            (5, true) when lat < 46.7 && lon > 7.04 => "IT",
            (5, true) when lon < 8.3 => "FR",
            _ => null,
        };
    }

    /// <summary>The code in front of the place ("79761 Waldshut"), not a house number at the end.</summary>
    [GeneratedRegex(@"(?<![\d\p{L}-])\d{4,5}(?=\s+\p{L})")]
    private static partial Regex Postcode();
}
