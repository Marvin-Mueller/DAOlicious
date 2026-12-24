using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Names written apart that the entries hold as one word: read word by word, "Frittier-Fett" is any fat, "Rotwein-Sauce" is wine and
/// "Eier von der Wildgans" are eggs next to a goose. A sausage goes by its own name ("Wildgans-Leberwurst"): the bird in
/// front would say that no pork is in it.
/// </summary>
internal static partial class NamesInOneWord
{
    /// <summary>The text with these names in one word.</summary>
    public static string Respell(string text) =>
        EggOfABird().Replace(
            EggBehindABird().Replace(Hyphenated().Replace(InFrontOfASausage().Replace(text, string.Empty), "${front}${food}"), m => EggOf(m.Groups["bird"].Value)),
            m => EggOf(m.Groups["bird"].Value));

    private static string EggOf(string bird) => bird.ToUpperInvariant()[..5] switch
    {
        "WILDG" => "wildgansei",
        "WILDT" => "wildtaubenei",
        _ => "ringeltaubenei",
    };

    [GeneratedRegex(@"(?<!\p{L})(?:(?<front>brat|back|koch|fritt?ier|fritt?eusen)[\s-](?<food>(?:fett|öl)e?)|(?<front>(?:wild|feld)hasen)-(?<food>pfeffer)|(?<front>(?:rot|weiß|weiss|port)?wein)-(?<food>(?:sauce|soße|sosse)n?))(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hyphenated();

    private const string Bird = "(?<bird>wildg(?:ans|änsen?|aensen?)|wildtauben?|ringeltauben?)";

    /// <summary>Not the article: "1 Wildgans ein Stück".</summary>
    private const string Egg = "ei(?:ern?|gelbe?|weiße?|weisse?)?";

    [GeneratedRegex($@"(?<!\p{{L}}){Bird}[\s-]?{Egg}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EggBehindABird();

    [GeneratedRegex($@"(?<!\p{{L}}){Egg}\s+(?:von(?:\s+(?:der|einer))?|der|einer)\s+{Bird}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EggOfABird();

    [GeneratedRegex(@"(?<!\p{L})(?:wildhasen?|feldhasen?|wildg(?:ans|änse|aense)|wildtauben?|ringeltauben?)[\s-]?(?=\p{L}*(?:wurst|würste?|wuerste?|salami)(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InFrontOfASausage();
}
