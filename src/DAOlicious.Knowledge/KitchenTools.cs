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

    [GeneratedRegex("""
        ^(?:(?:hilfe\s+)?(?:der|dem|den|des|einer|einem|einen|eines)\s+(?:\p{L}+e[nr]\s+)?)?
        \p{L}*(?:presse|stampfer|schäler|reibe|hobel|schneider|klopfer|mühle|messer|mörser|mixer|häcksler|zerkleinerer|gabel|löffel|sieb|zange|pinsel
        |pinzette|bürste|wolf|quirl|schneebesen|stecher|teiler|entkerner|entsteiner|portionierer|schleuder|thermometer|rei(?:ss|ß)er|roller|teigrolle|nudelholz
        |maschine|automat|aufschäumer|schere|hacker|besteck|wiege|schaber|knacker|trenner|wender)s?(?:\s+bearbeitet)?$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Tool();
}
