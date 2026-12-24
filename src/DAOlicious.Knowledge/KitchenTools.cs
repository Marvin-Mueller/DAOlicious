using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Knoblauch, mit der Knoblauchpresse gepresst": a tool named after the food it works on is no food. Ingest only.
/// </summary>
internal static partial class KitchenTools
{
    /// <summary>
    /// Whether the text behind a "mit" names nothing but a tool. The whole text on purpose: "pfeffer aus der mühle" is a
    /// food. Skewers are left out, because a "Fleischspieß" is eaten.
    /// </summary>
    public static bool IsOnly(string text) => Tool().IsMatch(text);

    /// <summary>
    /// Any word may stand in front of an ending only a tool has. The endings foods share ("Seewolf", "Hummerschere",
    /// "Krebszange", "Rinderroller", the sausage "Knacker") count only in the tools spelled out.
    /// </summary>
    [GeneratedRegex("""
        ^(?:(?:hilfe\s+)?(?:der|dem|den|des|einer|einem|einen|eines)\s+(?:\p{L}+e[nr]\s+)?)?
        (?:\p{L}*(?:presse|stampfer|schäler|reibe|hobel|schneider|klopfer|mühle|messer|mörser|mixer|häcksler|zerkleinerer|gabel|löffel|sieb|pinsel
        |pinzette|bürste|quirl|schneebesen|stecher|teiler|entkerner|entsteiner|portionierer|schleuder|thermometer|rei(?:ss|ß)er|teigrolle|nudelholz
        |maschine|automat|aufschäumer|hacker|besteck|wiege|schaber|trenner|wender)
        |(?:fleisch)?wolf|(?:küchen|geflügel|kräuter|haushalts|schnittlauch)?schere|(?:küchen|grill|spargel|gräten|servier|knoblauch)?zange
        |(?:pizza|teig|nudel|kräuter)roller|(?:nu(?:ss|ß)|eier)knacker)s?(?:\s+bearbeitet)?$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Tool();
}
