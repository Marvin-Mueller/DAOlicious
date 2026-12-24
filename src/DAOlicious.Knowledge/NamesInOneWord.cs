using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Names written apart that the entries hold as one word: read word by word, "Frittier-Fett" is any fat, "Rotwein-Sauce" is wine and
/// "Eier von der Wildgans" are eggs next to a goose.
/// </summary>
internal static partial class NamesInOneWord
{
    /// <summary>The text with these names in one word.</summary>
    public static string Respell(string text) =>
        EggOfABird().Replace(
            EggBehindABird().Replace(Hyphenated().Replace(text, "${front}${food}"), m => EggOf(m.Groups["bird"].Value)),
            m => EggOf(m.Groups["bird"].Value));

    private static string EggOf(string bird)
    {
        if (bird.StartsWith("ringel", StringComparison.OrdinalIgnoreCase))
        {
            return "ringeltaubenei";
        }

        return bird.StartsWith("wildg", StringComparison.OrdinalIgnoreCase) ? "wildgansei" : "wildtaubenei";
    }

    [GeneratedRegex(@"(?<!\p{L})(?:(?<front>brat|back|koch|fritt?ier|fritt?eusen)-(?<food>(?:fett|öl)e?)|(?<front>(?:rot|weiß|weiss|port)?wein)-(?<food>(?:sauce|soße|sosse)n?))(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hyphenated();

    private const string Bird = "(?<bird>wildg(?:ans|änsen?)|wildtauben?|ringeltauben?)";

    [GeneratedRegex($@"(?<!\p{{L}}){Bird}[\s-]ei(?:er)?n?(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EggBehindABird();

    [GeneratedRegex($@"(?<!\p{{L}})ei(?:er)?n?\s+(?:von(?:\s+(?:der|einer))?|der|einer)\s+{Bird}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EggOfABird();
}
