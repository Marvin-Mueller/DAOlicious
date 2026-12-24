using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>Whether the cocoa of a line is the content of its chocolate ("Schokolade, 70 % Kakao") or a food next to it.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// White chocolate replaces the cocoa of the chocolate, but leaves the cocoa powder of "Schokolade und
    /// 1 EL Kakao (100 %)" in the dish. When in doubt the cocoa is a food of its own: a missing swap is the strict side.
    /// </summary>
    private static string WithoutCocoaContent(string text) =>
        CocoaContentRegex().Replace(text, m => m.Groups["share"].Success || IsContentOfAChocolate(text, m) ? " " : m.Value);

    private static bool IsContentOfAChocolate(string text, Match cocoa)
    {
        var before = text[..cocoa.Index];
        return (OpenBracket().Match(before) is { Success: true } bracket && !JoinedCocoa().IsMatch(bracket.Groups["inside"].Value))
            || (ChocolateWord().Matches(before) is { Count: > 0 } chocolates
                ? !JoinedCocoa().IsMatch(BracketRegex().Replace(before[(chocolates[^1].Index + chocolates[^1].Length)..], " "))
                : ChocolateNext().IsMatch(text[(cocoa.Index + cocoa.Length)..]));
    }

    /// <summary>
    /// "70 % Kakao", "Kakao mind. 70 %", "Kakaoanteil", but not "20 % Kakaopulver" and not the first food of
    /// "Kakao 30 % Haselnüsse", where the number may belong to the next one.
    /// </summary>
    [GeneratedRegex("""
        \d+\s*(?:%|prozent)[\s(]*(?:(?:bio|edel|fairtrade)[\s-]*)?kakao(?:-?(?:trocken)?masse|-?anteil|-?gehalt|-?bestandteilen?)?\b(?!-)
        | \bkakao(?:-?(?:trocken)?masse)?[\s:(]*(?:(?:mindestens|mind\.?|min\.?|ca\.?)\s*)?\d+\s*(?:%|prozent)(?!\s*(?!(?:und|mit|oder)\b)\p{L})
        | (?<share>\bkakao-?(?:anteil|gehalt)\w*)
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CocoaContentRegex();

    /// <summary>What stands between a chocolate and a cocoa of its own: a joining word, or an amount only the cocoa has.</summary>
    [GeneratedRegex("""
        (?:(?<!\d\s*)(?:\b(?:und|sowie|samt|plus|oder|bzw)\b|[+&/]))
        | (?:\d\s*(?:[km]?g|[cdm]?l|el|tl|msp|esslöffel|teelöffel|kl|prisen?|tassen?|päckchen|pck|pkg|packung|stück|becher|löffel)\b
           |\b(?:etwas|wenig|prise|msp|messerspitze|schuss|löffel|extra|zusätzlich))\b\.?(?:(?!\bmit\b)[^,;(])*$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex JoinedCocoa();

    [GeneratedRegex(@"\((?<inside>[^()]*)$", RegexOptions.CultureInvariant)]
    private static partial Regex OpenBracket();

    [GeneratedRegex(@"\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex BracketRegex();

    [GeneratedRegex(@"\p{L}*(?:schok|schogg|[ck]o?uvert|zartbitter|edelbitter)\p{L}*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChocolateWord();

    /// <summary>"70 % Kakao <b>Edelbitter-Schokolade</b>", but not "70 % Kakao <b>und</b> Schokolade".</summary>
    [GeneratedRegex(@"^(?:(?!\b(?:und|sowie|samt|plus|oder|mit)\b)[^,;(+&/])*(?:schok|schogg|[ck]o?uvert|zartbitter|edelbitter)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChocolateNext();
}
