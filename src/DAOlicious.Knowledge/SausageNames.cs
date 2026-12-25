using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the names of two sausages [WURST], so every compound meets the same entries:
/// "Cervelas", "Servela" and "Zervelat" read "Cervelat"; "Geflügelwiener", "Wienerle" and
/// "Frankfurter" read "Wienerli". The words for the second one are adjectives of a city too
/// ("Wiener Schnitzel", "Frankfurter Kranz"), so they only count as a sausage where no noun follows.
/// </summary>
internal static partial class SausageNames
{
    /// <summary>
    /// Words that say something of the sausage or of the noun behind them ("Frankfurter <b>Bio</b> Kräuter"),
    /// so the word that follows decides.
    /// </summary>
    private const string Describing =
        "(?:extra|vegan|vegetarisch|bio|tk|frisch|fertig|heiß|heiss|warm|kalt|roh|gut|dick|dünn|duenn|fein|grob|klein|quer|längs|laengs)";

    /// <summary>Words that may follow a sausage without being the food the city word describes.</summary>
    private const string NoNoun =
        "(?:und|oder|sowie|bzw|mit|ohne|vom|von|aus|in|im|am|für|fuer|zum|zur|nach|à|je|pro|ca"
        + "|k?g|gramm|stk|stück|stueck|paar|er|packung|pack|dose|b(?:ü|ue)chse|glas"
        + "|(?:auf|klein|fein|grob|ab|vor|tief)?(?:ge)?(?:schnitten|würfelt|wuerfelt|viertelt|halbiert|räuchert|raeuchert|brüht|brueht|kocht|braten|grillt|kühlt|kuehlt|froren|häutet|haeutet|macht|wärmt|waermt|tropft|pellt|waschen|hackt))";

    /// <summary>
    /// Foods the city word describes from behind: "Tortenboden, Wiener", "Grüne Soße (Frankfurter)". Those
    /// that are also eaten with the sausage count in a bracket only: "Brötchen, Wiener" may be two foods.
    /// </summary>
    private const string FoodOfTheCity =
        @"(?:(?:schnitzel|kaffee|boden)[\s,(]+"
        + @"|(?:mehl|grie(?:ß|ss)(?:ler)?|kr(?:ä|ae)uter|kranz|melange|gr(?:ü|ue)ne\s+(?:so(?:ß|ss)e|sauce))\s*[,(]\s*"
        + @"|(?:br(?:ö|oe)tchen|salat)\s*\(\s*)";

    /// <summary>"Senf <b>für 4 heiße </b>Wiener", "Senf <b>für Wiener und </b>Frankfurter": what the food is for is not in it.</summary>
    private const string MeantFor =
        @"(?<!\p{L})f(?:ü|ue)r\s(?:(?:die|den|das|eine?n?|\d+|hei(?:ß|ss)en?|warmen?|kleinen?)\s)*"
        + @"(?:(?:wiener|frankfurter|w(?:ü|ue)rstchen)\p{L}*\s(?:und|oder)\s)?[\p{L}\p{Pd}]*";

    /// <summary>A number or a quotation mark says nothing about the word behind it: "Frankfurter 7 Kräuter".</summary>
    private const string Skipped = @"\s\p{N}""'„“”‚‘’«»";

    [GeneratedRegex(
        $@"(?<!{MeantFor})(?:"
        + $@"(?<!{FoodOfTheCity})(?:wiener|frankfurter)(?:le|l|n|s)?(?!\p{{L}})"
        + $@"(?=[{Skipped}]*(?:(?:\p{{Pd}}\s[{Skipped}]*)?{Describing}(?!\p{{Pd}}?\p{{L}})[{Skipped}]*)*"
        + $@"(?:\z|[^{Skipped}\p{{L}}\p{{Pd}}]|(?:\p{{Pd}}\s[{Skipped}]*)?{NoNoun}(?!\p{{Pd}}?\p{{L}})))"
        + @"|frankfurterli(?=s?(?!\p{L})))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wienerli();

    /// <summary>The "s" of "Servelasalat" belongs to the salad.</summary>
    [GeneratedRegex($@"(?<!{MeantFor})[csz]ervela(?:t|s(?!alat))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cervelat();

    /// <summary>The text with every such sausage in its one spelling.</summary>
    public static string Respell(string text) => Cervelat().Replace(Wienerli().Replace(text, "wienerli"), "cervelat");

    [GeneratedRegex(@"w(?:ü|ue)rsten?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sausages();

    /// <summary>"Bratwürste" as "Bratwurst": the histamine list names every sausage in the singular.</summary>
    public static string InSingular(string text) => Sausages().Replace(text, "wurst");

    /// <summary>
    /// The name without the animal a sausage is made of ("Bratwurst <b>vom Kalb </b>mit Sauerkraut"), or null
    /// when it names none. The matched entries say what is a sausage and what an animal; a dish with
    /// ham in it ("Saltimbocca") is no sausage, its meat is fresh.
    /// </summary>
    public static string? WithoutAnimalBehind(string name, IReadOnlyList<TraitEntry> entries)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var of = 1; of < words.Length - 1; of++)
        {
            if (words[of].ToUpperInvariant() is "VOM" or "VON" or "AUS"
                && IsSausage(string.Join(' ', words[..of]), entries)
                && LastWordOfAnimal(words, of + 1, entries) is { } last)
            {
                return string.Join(' ', [.. words[..of], .. words[(last + 1)..]]);
            }
        }

        return null;
    }

    private static bool IsSausage(string name, IReadOnlyList<TraitEntry> entries)
    {
        var sausage = TraitMatcher.Fold(Respell(name));
        return entries.Any(e => e is { Sausage: true, Bake: false } && EndsWithWordOf(sausage, e.Key));
    }

    /// <summary>"vom <b>Kalb</b>", "aus Schweizer <b>Poulet</b>", "aus Kalb- und <b>Schweinefleisch</b>".</summary>
    private static int? LastWordOfAnimal(string[] words, int from, IReadOnlyList<TraitEntry> entries)
    {
        var last = from;
        while (!IsAnimal(words[last]))
        {
            // Two describing words at most, and never into the next food ("aus Tofu mit Rohschinken").
            if (last == from + 2 || last + 1 == words.Length || words[last][^1] == ',' || Joins(words[last + 1]))
            {
                return null;
            }

            last++;
        }

        while (last + 2 < words.Length && words[last + 1].ToUpperInvariant() is "UND" or "ODER" && IsAnimal(words[last + 2]))
        {
            last += 2;
        }

        return last;

        static bool Joins(string word)
        {
            return word.ToUpperInvariant() is "MIT" or "OHNE" or "IN" or "IM" or "AUF" or "UND" or "ODER" or "VOM" or "VON" or "AUS";
        }

        bool IsAnimal(string word)
        {
            var folded = TraitMatcher.Fold(word);
            return entries.Any(e => e is { Sausage: false, MeatForm: false } && e.Contains.HasFlag(FoodTraits.Meat)
                && folded.Contains(e.Key, StringComparison.Ordinal));
        }
    }

    private static bool EndsWithWordOf(string text, string key) =>
        text.LastIndexOf(key, StringComparison.Ordinal) is >= 0 and var at && !text[(at + key.Length)..].Contains(' ', StringComparison.Ordinal);
}
