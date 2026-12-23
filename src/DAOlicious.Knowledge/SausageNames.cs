using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the names of two sausages [WURST], so every compound meets the same entries:
/// "Cervelas", "Servela" and "Zervelat" read "Cervelat"; "Geflügelwiener", "Wienerle" and
/// "Frankfurter" read "Wienerli". The words for the second one are adjectives of a city too
/// ("Wiener Schnitzel", "Frankfurter Kranz"), so they only count as a sausage where no noun follows.
/// </summary>
internal static partial class SausageNames
{
    /// <summary>Words that may follow a sausage without being the food the city word describes.</summary>
    private const string NoNoun =
        "(?:und|oder|sowie|bzw|mit|ohne|vom|von|aus|in|im|für|fuer|zum|zur|nach|à|je|ca|extra|vegan|vegetarisch|bio|tk"
        + "|heiß|heiss|warm|kalt|roh|gut|dick|dünn|duenn|fein|grob|klein|quer|längs|laengs"
        + "|(?:auf|klein|fein|grob|ab|vor|tief)?(?:ge)?(?:schnitten|würfelt|wuerfelt|viertelt|halbiert|räuchert|raeuchert|brüht|brueht|kocht|braten|grillt|kühlt|kuehlt|froren|häutet|haeutet))";

    [GeneratedRegex(
        @"(?<!(?:schnitzel|kaffee|boden)[\s,(]+)(?:wiener|frankfurter)(?:le|l|n|s)?(?!\p{L})"
        + $@"(?=\s*(?:\z|[^\s\p{{L}}\p{{Pd}}])|\s+(?:\p{{Pd}}\s+)?{NoNoun}(?!\p{{L}}))"
        + @"|frankfurterli(?=s?(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wienerli();

    /// <summary>The "s" of "Servelasalat" belongs to the salad.</summary>
    [GeneratedRegex(@"[csz]ervela(?:t|s(?!alat))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cervelat();

    [GeneratedRegex(
        @"\A(?<sausage>.*(?:wurst|würste|wuerste|würstchen|wuerstchen|würstli|wuerstli|wienerli|cervelat|salami|lyoner|landjäger|landjaeger|salsiz|merguez)[ns]?)\s+(?:vom|von|aus)\s",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OfAnAnimal();

    /// <summary>The text with every such sausage in its one spelling.</summary>
    public static string Respell(string text) => Cervelat().Replace(Wienerli().Replace(text, "wienerli"), "cervelat");

    /// <summary>
    /// "Cervelat vom Poulet" is as aged as any cervelat: the fresh meat it is made of, the last word
    /// of the name, says nothing about its histamine.
    /// </summary>
    public static string WithoutAnimalBehind(string name) =>
        OfAnAnimal().Match(name) is { Success: true } match ? match.Groups["sausage"].Value : name;
}
