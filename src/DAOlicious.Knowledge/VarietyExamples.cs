using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Some varieties of potato, apple and pear carry the name of another food: the potato "Granola",
/// the pear "Forelle" (trout), the apple "Champagner-Renette". As an example of the plain food
/// ("Kartoffeln (z. B. Charlotte, Granola)") such a name brings no allergens, so it leaves the text
/// before the traits are read.
///
/// Only the names listed here go, and only behind their own food; every other word of the line
/// stays and counts ("Kartoffeln (z. B. Charlotte, Butter)", "Müesli (z. B. Granola)"). So does
/// everything from a word like "mit" or "zu" on: that is served with the food. A variety
/// belongs in the list when its name matches an entry in traits.json; the others need nothing.
/// </summary>
internal static partial class VarietyExamples
{
    /// <summary>Words that describe the food and may stand between it and its examples.</summary>
    private const string Described =
        @"(?:[,\s]*(?<!\p{L})(?:drilling|vorwiegend|überwiegend|festkochend|mehligkochend|fest|mehlig|kochend|säuerlich|süss|süß|sauer|klein|mittelgross|mittelgroß|gross|groß|neu|reif|saftig|knackig|mürb|geschält|ungeschält|bio)(?:er|es|en|e)?(?!\p{L}))*";

    private const string Marker =
        @"(?<!\p{L})(?:z\.?\s?b(?!\p{L})\.?|zum\s+beispiel|beispielsweise|bspw\.?|sorten?)(?!\p{L}):?";

    /// <summary>The line without the listed variety names given as examples; any other text unchanged.</summary>
    public static string Drop(string text) => ExamplesRegex().Replace(text, m =>
    {
        var variety = (m.Groups["potato"].Success, m.Groups["apple"].Success) switch
        {
            (true, _) => PotatoRegex(),
            (_, true) => AppleRegex(),
            _ => PearRegex(),
        };
        // Without brackets only the first name is surely an example: "Birnen, z. B. Williams und
        // Forelle" may be two foods. Split keeps the separators at the odd places.
        var parts = SeparatorRegex().Split(m.Groups["names"].Value);
        var examples = m.Groups["bracket"].Success ? parts.Length : 1;
        for (var i = 0; i < examples; i += 2)
        {
            // "z. B. mit Joghurt, Granola" names what goes with the food, up to the end of the list.
            if (CompanyRegex().IsMatch(parts[i]))
            {
                break;
            }

            parts[i] = variety.IsMatch(parts[i]) ? string.Empty : parts[i];
        }

        return m.Groups["lead"].Value + string.Concat(parts);
    });

    // Only the raw food itself: "Bratkartoffeln" are a dish and "Granatapfel" is no apple.
    [GeneratedRegex(
        @"(?<lead>(?<!\p{L})(?:(?:speise|tafel|koch|back|salat|raclette|pell|früh|sommer|herbst|winter|lager)-?)?"
        + @"(?:(?<potato>kartoffel(?:n|\(n\))?|erdäpfel|erdapfel)|(?<apple>äpfel|apfel)|birnen?)(?!\p{L})"
        + Described + @"(?:\s*(?<bracket>\()" + Described + @"[,\s]*|[,\s]+)" + Marker + @")(?<names>[^()]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExamplesRegex();

    [GeneratedRegex(@"([,;/]|\s(?:und|oder|bzw\.?|sowie)\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeparatorRegex();

    [GeneratedRegex(
        @"(?<!\p{L})(?:mit|samt|nebst|neben|dazu|zu|zum|zur|für|fürs|auf|aufs|in|im|ins|an|am|bei|beim|als|statt)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CompanyRegex();

    [GeneratedRegex(@"^\s*granola\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PotatoRegex();

    [GeneratedRegex(
        @"^\s*(?:champagner[-\s]?renetten?|(?:rheinische\s)?schafs?nasen?|(?:altländer\s)?pfannkuchen(?:apfel|äpfel)|himbeer(?:apfel|äpfel))\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AppleRegex();

    [GeneratedRegex(
        @"^\s*(?:(?:nordhäuser\s)?(?:winter)?forellen?|speckbirnen?|champagner[-\s]?bratbirnen?)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PearRegex();
}
