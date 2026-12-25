using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Kirsch" alone is the spirit. In "Kirsch- und Rhabarberkompott" the hyphen says that the word lacks its end, and in
/// "Kirsch Kuchen" the end stands apart: both are read like "Kirsch-Kompott", the cherry with a possible spirit.
/// Without this the line would hide the fruit from an allergy to it.
/// </summary>
internal static partial class SplitCherryNames
{
    private const string Spirit = @"(?:wasser|w(?:ä|ae)sser|schn(?:a|ä|ae)ps(?:e|li)?|br(?:a|ä|ae)nde?|geiste?r?|destillate?|trester|eaux?-de-vie)(?!\p{L})";

    private const string Joining = @"(?:[,&/+]|(?:und|oder|u\.|bzw\.?|sowie|resp\.?)(?!\p{L}))";

    private const string Bake =
        @"(?:kuchen|k(?:ü|ue)chlein|torten?|t(?:ö|oe)rtchen|tarte?s?|w(?:ä|ae)he|streusel|strudel|crumble|muffins?|auflauf|michel|eis|eiscreme|glac(?:e|é)|sorbet|parfait|gr(?:ü|ue)tze|cr(?:e|è)me|creme|dessert|kaltschale|clafoutis|cobbler|pies?|taschen?|plunder|sauce|so(?:ß|ss)e)(?!\p{L})";

    /// <summary>What a list completes is known only at its end: "Kirsch-, Zwetschgen- und Himbeergeist" are three spirits.</summary>
    [GeneratedRegex(
        $@"(?<!\p{{L}}|zuger[\x20-])kirsch(?:-(?=\s+\p{{L}})|\s?-(?=\s*{Joining}\s*(?:{Joining}\s*)?\p{{L}}))(?!(?>\s*{Joining}\s*(?:\p{{L}}+-(?=\s*{Joining}))?)*\s*(?:\p{{L}}+e[mnrs]\s+)?[\p{{L}}-]*?{Spirit})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithoutItsEnd();

    /// <summary>With another word between them, as in "Kirsch &amp; Mandel Kuchen", the cake has to stand apart too: "Kirsch und Mandelkuchen" may be two foods.</summary>
    [GeneratedRegex(
        $@"(?<!\p{{L}}|zuger[\x20-])kirsch(?:(?<apart>\x20)(?=\p{{L}}*{Bake})|(?=\x20{Joining}\x20\p{{L}}+[\x20-]{Bake}))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndStandsApart();

    /// <summary>
    /// A spoon or a small glass measures the spirit: "2 EL Kirsch und Vanille Eis" are two foods. Larger amounts can be a sauce or an ice cream.
    /// </summary>
    [GeneratedRegex(
        $@"(?:(?<!\p{{L}})(?:el|tl|essl(?:ö|oe)ffel|teel(?:ö|oe)ffel|schuss|spritzer|gl(?:ä|ae)schen)\.?|(?<!\d)\d\s*cl|(?<![\d.,])\d{{1,2}}\s*ml)\s+kirsch(?=\x20{Joining}\x20\p{{L}}+[\x20-]{Bake})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Measured();

    /// <summary>The name of a line has lost its amount, so the line decides for both.</summary>
    public static (string Name, string Line) NameMeasuredSpirit(string name, string line) =>
        Measured().IsMatch(line) ? (AsSpirit(name), AsSpirit(line)) : (name, line);

    private static string AsSpirit(string text) => EndStandsApart().Replace(text, m => m.Groups["apart"].Success ? m.Value : "Kirschwasser");

    /// <summary>The parts of a choice, where "Kirsch- oder Mohnkuchen" stays one: on its own the first half would be the spirit.</summary>
    public static List<string> KeepWhole(string[] parts, string separator)
    {
        List<string> whole = [];
        foreach (var part in parts)
        {
            if (whole is [.., var last] && last.EndsWith('-', StringComparison.Ordinal) && WithoutItsEnd().IsMatch(last + separator + part, last.LastIndexOf(' ', StringComparison.Ordinal) + 1))
            {
                whole[^1] = last + separator + part;
            }
            else
            {
                whole.Add(part);
            }
        }

        return whole;
    }

    /// <summary>A hyphen in front of another word is what tells the cherry from the spirit in traits.json, so the fruit itself takes the place of the missing end.</summary>
    public static string Respell(string text) =>
        EndStandsApart().Replace(WithoutItsEnd().Replace(text, "Kirsch-Kirschen "), m => m.Groups["apart"].Success ? "Kirsch-" : "Kirsch-Kirschen");
}
