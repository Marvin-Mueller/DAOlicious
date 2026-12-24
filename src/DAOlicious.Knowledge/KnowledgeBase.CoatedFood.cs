using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Which food of a recipe line wears the coating, for a line whose shown name has lost the word "paniert".
/// "Schnitzel, paniert" is shown as "Schnitzel" and "Reis, Schnitzel paniert" as "Reis": only the first may
/// become "… mit glutenfreier Panade". In doubt the answer is no, and the swap keeps its plain name.
/// </summary>
public sealed partial class KnowledgeBase
{
    private static bool CoatsShownFood(string raw, string shown)
    {
        var coated = AnyBreadedWord().Match(raw);
        var firstEnd = raw.IndexOfAny([',', '(', ';']);
        if (!coated.Success || firstEnd < 0 || firstEnd > coated.Index)
        {
            return false;
        }

        var first = raw[..firstEnd];
        var elsewhere = raw.IndexOf(shown, firstEnd, StringComparison.OrdinalIgnoreCase) >= 0
            && !first.Contains(shown, StringComparison.OrdinalIgnoreCase);
        return !elsewhere && !JoiningWord().IsMatch(first) && !AddedFood().IsMatch(first)
            && OnlySaysHow(raw[firstEnd..coated.Index]) && OnlySaysHow(raw[(coated.Index + coated.Length)..]);
    }

    /// <summary>
    /// Whether every word is known to say how the food is cut, kept or cooked. Any other word may be a second food, the
    /// one that is really breaded ("Pommes, panierte und frittierte Schnitzel"), however it is written.
    /// </summary>
    private static bool OnlySaysHow(string words) =>
        !AnyWord().IsMatch(SaysHow().Replace(Tied().Replace(words, " "), " "));

    /// <summary>Also "vorpaniert" and "mehlpaniert"; not "unpaniert".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?!un(?:ge)?paniert)\p{L}*paniert(?:e[mnrs]?)?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyBreadedWord();

    /// <summary>Words that bring a second food into the line.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:mit|auf|an|zu|dazu|daneben|neben|nebst|samt|sowie|plus)(?!\p{L})|[+&;]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddedFood();

    /// <summary>
    /// Words that tie a food to the first one: "vom Schwein", "in Sesam", "(Kalb)", "ohne Haut", "mit Semmelbröseln". A chicken
    /// in brackets is left out: "Reis (Hähnchen), paniert" is no breaded rice.
    /// </summary>
    [GeneratedRegex(@"(?<!\p{L})(?:(?:vo[mn]|aus|in|ohne)\s\p{L}[\p{L}-]*(?:\s(?:und|oder)\s\p{L}[\p{L}-]*)?|mit\s(?:\p{L}+e[mnrs]?\s)?\p{L}*(?:panier(?:ung|mehl)|panade|brösel|panko)\p{L}{0,2}|zum\s(?:aus)?(?:braten|backen|frittieren)|nach\s(?:belieben|\p{L}+er\sart)|(?:wiener|mailänder)\sart|am\sbesten)(?!\p{L})|\((?:schwein|kalb|rind|pute|truthahn|lamm)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tied();

    [GeneratedRegex(@"(?<!\p{L})(?:(?:un|vor)?paniert|dünn|dick|flach|fein|grob|klein|gro(?:ß|ss)|mittelgro(?:ß|ss)|zart|mager|(?:flach|weich|platt)?geklopft|plattiert|(?:auf|zu)?geschnitten|halbiert|geviertelt|geschält|entgrätet|entbeint|gewaschen|gewürzt|gesalzen|gepfeffert|mariniert|gefüllt|gemehlt|bemehlt|gewendet|geschwenkt|gekocht|(?:vor|an)?gebraten|(?:vor|aus)?gebacken|(?:vor)?gegart|(?:vor)?frittiert|(?:tief)?gekühlt|(?:tief)?gefroren|aufgetaut|frisch|roh|warm|kalt|knusprig|goldbraun|goldgelb|klassisch|natur|vegan|vegetarisch|bio|(?:küchen|pfannen|ofen)?fertig|bereits|schon|vorher|selbst|selber|hausgemacht|gekauft|leicht|gut|sehr|doppelt|optional|wahlweise|eventuell|evtl|ggf|gerne?|auch|aber|und|oder|ca|circa|etwa|je|pro|à|z|b|zb|tk|xl|xxl|k?g|ml|[cm]m|stk|stück|scheiben?|streifen|würfeln?|pck|pkg|packung)(?:e[mnrs]?)?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SaysHow();

    [GeneratedRegex(@"\p{L}", RegexOptions.CultureInvariant)]
    private static partial Regex AnyWord();
}
