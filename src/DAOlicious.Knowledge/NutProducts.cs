using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the drink, the oil and the flavouring made of cashews or pistachios. They hold little or
/// none of the nut's fructans and GOS, but "Cashewnuss-Drink", "Pistazien-Kernöl" or "Cashewmilch (aus
/// Cashewkernen)" would read as the nut itself and even get its swaps.
///
/// "Milch" counts only where the name ends: "Cashew-Milch-Schokolade" may be milk chocolate with cashews, so its
/// milk stays. A drink, an oil or a flavouring may go on ("Cashew-Drink Vanille", "Pistazien-Öl nativ").
/// "Cashew Milch" written apart may be two foods with a missing comma and keeps its milk too.
/// </summary>
internal static partial class NutProducts
{
    private const string Describing =
        @"(?:(?:un|leicht\x20+)?ges(?:ü|ue)(?:ss|ß)t|bio|natur|nature|pur|barista|kalt|warm|lauwarm|heiss|heiß|kaltgepresst|ger(?:ö|oe)stet|selbst\x20?gemacht|hausgemacht)(?:e[mnrs]?)?";

    private const string NameEnds =
        $@"(?![\p{{L}}-]|\x20+-|\x20+(?!(?:{Describing}|mit|und|oder|sowie|bzw|ohne|aus|für|zum|zur|nach|statt|von|in|im|als|ca|evtl|optional)(?!\p{{L}}))\p{{L}})";

    [GeneratedRegex(
        $@"(?<nut>cashew|pistazie)n?[-\x20]?(?:(?:kern|nuss|nuß)[-\x20]?)?(?<product>(?<!\x20)milch{NameEnds}|(?:drink|öl|oel|aroma)(?![\p{{L}}-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Product();

    /// <summary>What the product is made of, said once more. Any other food in the same bracket stays.</summary>
    [GeneratedRegex(
        $@"(?<product>(?<nut>cashew|pistazie)n?(?:milch|drink|öl|aroma)(?:,?\x20+{Describing})*)(?:,?\x20+|\x20*(?<bracket>\()\x20*)aus\x20+(?:(?:roh|ganz|geröstet|gemahlen|gehackt|eingeweicht|geschält|gesalzen|ungesalzen|blanchiert|bio)(?:en)?[-\x20]+)*\k<nut>n?(?:-?(?:kern|nuss|nüss|nuess|mus)(?:en?)?|s)?(?![\p{{L}}-])(?(bracket)\x20*(?<closed>\))?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfItsNut();

    /// <summary>The text with every such product read as the one entry traits.json has for it.</summary>
    public static string Respell(string text) =>
        MadeOfItsNut().Replace(
            Product().Replace(text, m => (m.Groups["nut"].Value, m.Groups["product"].Value) switch
            {
                (['p' or 'P', ..] nut, var product) => $"{nut}n{Spelled(product)}",
                var (nut, product) => nut + Spelled(product),
            }),
            m => m.Groups["product"].Value + (m.Groups["bracket"].Success && !m.Groups["closed"].Success ? " (" : string.Empty));

    private static string Spelled(string product) =>
        product.Equals("oel", StringComparison.OrdinalIgnoreCase) ? "öl" : product;
}
