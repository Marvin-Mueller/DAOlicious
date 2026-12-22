using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Potatoes, apples and pears are sold by variety, and the varieties carry the names of other
/// foods: the potato "Granola", the pear "Forelle" (trout), the apple "Champagner-Renette". As an
/// example after the plain food ("Kartoffeln (z. B. Charlotte, Granola)") such a name says nothing
/// about allergens, so it leaves the text before the traits are read. Everywhere else an example is
/// the food the recipe has in mind and counts ("Käse (z. B. Tofu)").
///
/// When in doubt the example stays: a prepared food ("Kartoffeln (z. B. Kroketten)") or anything
/// that adds one ("z. B. mit Butter") is no variety.
/// </summary>
internal static partial class VarietyExamples
{
    /// <summary>Only the raw food itself: "Bratkartoffeln" may come with bacon, "Granatapfel" is no apple.</summary>
    private const string Food =
        @"(?<!\p{L})(?:(?:speise|tafel|koch|back|salat|raclette|früh|sommer|herbst|winter|lager)-?)?"
        + @"(?:kartoffel(?:n|\(n\))?|erdäpfel|erdapfel|äpfel|apfel|birnen?)(?!\p{L})";

    private const string Description =
        "(?:vorwiegend|überwiegend|fest|mehlig|kochend|säuerlich|süss|süß|sauer|saur|klein|mittel|gross|groß|neu|reif|saftig|knackig|mürb|rot|grün|geschält|ungeschält|bio)"
        + @"(?:kochend|gross|groß)?(?:e|er|es|en)?(?!\p{L})";

    private const string Marker =
        @"(?<!\p{L})(?:z\.?\s?b(?!\p{L})\.?|zum\s+beispiel|beispielsweise|bspw\.?|etwa|wie|sorten?)(?!\p{L}):?";

    /// <summary>The text without the variety names given as examples; any other text unchanged.</summary>
    public static string Drop(string text) =>
        ExamplesRegex().Replace(text, m => NoVarietyRegex().IsMatch(m.Groups["names"].Value) ? m.Value : m.Groups["food"].Value + " ");

    // In brackets every name counts as an example, without them only the first: what follows the
    // next comma, "und" or "oder" may be another food.
    [GeneratedRegex(
        $@"(?<food>{Food}(?:[,\s]+{Description})*)\s*(?:\(\s*(?:{Description}[,\s]+)*{Marker}(?<names>[^()]*)(?:\)|$)"
        + $@"|[,\s]\s*{Marker}(?<names>(?:(?!\s(?:und|oder)\s)[^,;()&+/])*))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExamplesRegex();

    [GeneratedRegex(
        @"(?<!\p{L})(?:mit|in|im|aus|als|zu|zum|für|ohne|nach|vom)(?!\p{L})"
        + @"|\d|\p{L}-?kartoffel|brat|krokett|gnocchi|rösti|pommes|frites|chips|wedges|puffer|püree|stock|knödel|klöss|klöß|nudel|salat|auflauf|gratin"
        + @"|kuchen|strudel|teig|brot|mus(?!\p{L})|saft|wein(?!\p{L})|most(?!\p{L})|schnaps|brand|cidre|cider|kompott|gelee|mehl"
        + @"|gebacken|gefüllt|getrocknet|gedörrt|dörr|konserve|dose|schwefelt",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoVarietyRegex();
}
