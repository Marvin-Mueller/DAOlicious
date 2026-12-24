using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the sauce and the spice mix named after cured fish [CURED], which hold no fish:
/// "Gravlax-Senf-Dill-Sauce", "Graved Lachssauce" and "Senfsauce für Gravlax" all read "graved lachs
/// sauce", which traits.json knows as an entry of its own. What else the name says ("Honig",
/// "Senf", "Dressing", the "Sahnesauce" for it) stays in front, so nothing it brings is lost.
/// Only honey, mustard and dill may stand in between: any other word ("Gravlax-Sahne-Sauce",
/// "Gravlax-Nudeln") may name a dish with the fish in it, and there the fish stays. Behind a space
/// they may start a second food: "Graved Lachs Honig-Senf-Sauce" reads as the fish and its sauce,
/// since a fish shown too much is the safer mistake. Only where a fish is named and a sauce follows:
/// "Graved Senfsauce" names none, and "Gravlax Dill-Gewürz" is the spice mix.
/// </summary>
internal static partial class CuredFishSauces
{
    /// <summary>One gap or one hyphen: in "Graved Lachs - Senfsauce" the dash separates two foods.</summary>
    private const string Join = $@"(?:\s+|{Hyphen})?";

    private const string Hyphen = @"[\u002D\u2010\u2011]";

    private const string Flavour = "(?:honig|senf|dill)";

    private const string Cured = $@"(?<!\p{{L}})(?:(?<fish>grav(?:ed|ad)?{Join}(?:lachs|lax)|beizlachs)|grav(?:ed|ad))";

    /// <summary>The end of the word counts: "Graved Lachs gewürzt" is the seasoned fish.</summary>
    private const string Head =
        @"(?:(?<sauce>saucen?|so(?:ß|ss)en?|(?<dressing>dressing)s?)|gew(?:ü|ue)rz(?:e|mischung(?:en)?|zubereitung)?|beize)(?!\p{L})";

    [GeneratedRegex(
        $@"{Cured}(?<apart>\s+(?={Flavour}))?(?<with>(?:{Join}{Flavour})*){Join}{Head}"
        + $@"|(?<with>(?<!\p{{L}})\p{{L}}*{Head})\s+(?:für|fuer|zum?)\s+(?:(?:den|einen)\s+)?{Cured}(?![\p{{L}}\u002D\u2010\u2011])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    /// <summary>
    /// "ohne" right in front leaves out all of it. Not "mit/ohne", as every "mit oder ohne" reads by now: there
    /// the fish may be in the food.
    /// </summary>
    [GeneratedRegex(@"(?<![\p{L}/])ohne\s+\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftOut();

    /// <summary>The text with every such sauce and spice mix in its one spelling.</summary>
    public static string Respell(string text) => Name().Replace(text, m =>
        $"{(IsFishAndSauce(m, text) ? "graved lachs, " : "")}{m.Groups["with"].Value} {m.Groups["dressing"].Value} graved lachs {(m.Groups["sauce"].Success ? "sauce" : "gewürz")}");

    /// <summary>
    /// The text without the cured fish in them, for asking which fish is left: "Forelle mit Gravlaxsauce"
    /// is the trout, "Sardellensauce für Gravlax" the anchovy.
    /// </summary>
    public static string Drop(string text) =>
        Name().Replace(text, m => IsFishAndSauce(m, text) ? m.Value : $" {m.Groups["with"].Value} ");

    private static bool IsFishAndSauce(Match name, string text) =>
        name.Groups["apart"].Success && name.Groups["fish"].Success && name.Groups["sauce"].Success
        && !LeftOut().IsMatch(text[..name.Index]);
}
