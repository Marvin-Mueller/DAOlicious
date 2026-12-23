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
        "(?:und|oder|sowie|bzw|mit|ohne|vom|von|aus|in|im|am|für|fuer|zum|zur|nach|à|je|pro|ca|extra|vegan|vegetarisch|bio|tk"
        + "|k?g|gramm|stk|stück|stueck|paar|er|packung|pack|dose|glas"
        + "|heiß|heiss|warm|kalt|roh|gut|dick|dünn|duenn|fein|grob|klein|quer|längs|laengs"
        + "|(?:auf|klein|fein|grob|ab|vor|tief)?(?:ge)?(?:schnitten|würfelt|wuerfelt|viertelt|halbiert|räuchert|raeuchert|brüht|brueht|kocht|braten|grillt|kühlt|kuehlt|froren|häutet|haeutet))";

    /// <summary>Foods the city word describes from behind: "Tortenboden, Wiener", "Grüne Soße (Frankfurter)".</summary>
    private const string FoodOfTheCity =
        @"(?:(?:schnitzel|kaffee|boden)[\s,(]+"
        + @"|(?:mehl|grie(?:ß|ss)(?:ler)?|kr(?:ä|ae)uter|kranz|melange|gr(?:ü|ue)ne\s+(?:so(?:ß|ss)e|sauce))\s*[,(]\s*)";

    /// <summary>A number or a quotation mark says nothing about the word behind it: "Frankfurter 7 Kräuter".</summary>
    private const string Skipped = @"\s\p{N}""'„“”‚‘’«»";

    [GeneratedRegex(
        $@"(?<!{FoodOfTheCity})(?:wiener|frankfurter)(?:le|l|n|s)?(?!\p{{L}})"
        + $@"(?=[{Skipped}]*(?:\z|[^{Skipped}\p{{L}}\p{{Pd}}]|(?:\p{{Pd}}\s+[{Skipped}]*)?{NoNoun}(?!\p{{Pd}}?\p{{L}})))"
        + @"|frankfurterli(?=s?(?!\p{L}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wienerli();

    /// <summary>The "s" of "Servelasalat" belongs to the salad.</summary>
    [GeneratedRegex(@"[csz]ervela(?:t|s(?!alat))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cervelat();

    [GeneratedRegex(@"\s(?:vom|von|aus)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OfAnAnimal();

    /// <summary>The text with every such sausage in its one spelling.</summary>
    public static string Respell(string text) => Cervelat().Replace(Wienerli().Replace(text, "wienerli"), "cervelat");

    /// <summary>
    /// "Cervelat vom Poulet" is as aged as any cervelat: the fresh meat it is made of, the last word
    /// of the name, says nothing about its histamine. The matched entries say what is a sausage.
    /// </summary>
    public static string WithoutAnimalBehind(string name, IReadOnlyList<TraitEntry> entries)
    {
        if (OfAnAnimal().Match(name) is not { Success: true } match)
        {
            return name;
        }

        var sausage = TraitMatcher.Fold(Respell(name[..match.Index]));
        return entries.Any(e => e.Sausage && EndsWithWordOf(sausage, e.Key)) ? name[..match.Index] : name;
    }

    private static bool EndsWithWordOf(string text, string key) =>
        text.LastIndexOf(key, StringComparison.Ordinal) is >= 0 and var at && !text[(at + key.Length)..].Contains(' ', StringComparison.Ordinal);
}
