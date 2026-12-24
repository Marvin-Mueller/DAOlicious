using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>Whether the cocoa of a line is the content of its chocolate ("Schokolade, 70 % Kakao") or a food next to it.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// White chocolate replaces the cocoa of the chocolate, but leaves the cocoa powder of "Schokolade und
    /// 1 EL Kakao (100 %)" in the dish. When in doubt the cocoa is a food of its own: a missing swap is the strict side.
    /// </summary>
    private static (string Text, bool HasCocoaBeside) WithoutCocoaContent(string text)
    {
        var hasCocoaBeside = false;
        var shareEnd = -1;
        var rest = CocoaContentRegex().Replace(text, cocoa =>
        {
            var chocolate = ChocolateWord().Matches(text[..cocoa.Index]).LastOrDefault();
            var from = chocolate is null ? -1 : chocolate.Index + chocolate.Length;

            // One chocolate has one cocoa content, so a second share is another cocoa.
            var isBehind = from >= 0 && shareEnd < from;
            var isContent = cocoa.Groups["share"].Success
                || (cocoa.Groups["named"] is { Success: true } named
                    ? isBehind && IsShareOfAChocolate(named.Value) && IsRightBehind(text[from..cocoa.Index])
                        && OnlyCutUp().IsMatch(text[(cocoa.Index + cocoa.Length)..])
                    : !HasAmountBehind(text, cocoa) && !IsPureCocoa(text, cocoa)
                        && ((isBehind && IsAboutTheChocolate(text[from..cocoa.Index])) || IsInFrontOfAChocolate(text, cocoa)));
            hasCocoaBeside |= !isContent;
            shareEnd = isContent ? cocoa.Index + cocoa.Length : shareEnd;
            return isContent ? " " : cocoa.Value;
        });
        return (rest, hasCocoaBeside);
    }

    /// <summary>
    /// "Kakao 20 %" is the fat of cocoa powder and "Kakao 99 %" the powder itself; the percentage of a chocolate lies between.
    /// </summary>
    private static bool IsShareOfAChocolate(string percent) =>
        int.TryParse(percent, NumberStyles.None, CultureInfo.InvariantCulture, out var share) && share is >= 25 and <= 95;

    /// <summary>
    /// "Kakao 70 %" names the powder just as well ("Schokolade, <b>gesiebter</b> Kakao 70 %"), so unlike in front of
    /// "70 % Kakao" every word between it and the chocolate has to be a known one.
    /// </summary>
    private static bool IsRightBehind(string between)
    {
        var pieces = PieceSeparator().Split(between);
        return LeadIn().IsMatch(pieces[^1]) && pieces[..^1].All(SaysNoFood);
    }

    /// <summary>
    /// Whether only the chocolate and its content can stand in the text between the two. Every piece behind a
    /// comma has to be a known word about them, because any other may be a food ("Schokolade, <b>Zucker</b>, Kakao 70 %").
    /// </summary>
    private static bool IsAboutTheChocolate(string between)
    {
        var beforeShare = RangeStart().Replace(LineBracketRegex().Replace(between, m => m.Value is [.., ')'] ? " " : m.Value), " ");
        var pieces = PieceSeparator().Split(beforeShare);
        return !JoiningCocoa().IsMatch(pieces[0]) && !AnyShare().IsMatch(beforeShare)
            && (pieces.Length == 1
                ? !AmountRegex().IsMatch(pieces[0])
                : LeadIn().IsMatch(pieces[^1]) && pieces[1..^1].All(SaysNoFood));
    }

    /// <summary>"gehackt", "100 g" and "z. B. Muster" between the chocolate and its content.</summary>
    private static bool SaysNoFood(string piece) =>
#pragma warning disable CA1308 // the preparation words are lower case by design
        AmountOnly().IsMatch(piece) || PreparationWords.Split(piece.ToLowerInvariant()).Food.Length == 0;
#pragma warning restore CA1308

    /// <summary>"70 % Kakao <b>Edelbitter-Schokolade</b>".</summary>
    private static bool IsInFrontOfAChocolate(string text, Match cocoa) => ChocolateNext().IsMatch(text[(cocoa.Index + cocoa.Length)..]);

    /// <summary>"70 % Kakao <b>2 EL</b>": what has an amount is a food.</summary>
    private static bool HasAmountBehind(string text, Match cocoa) =>
        AmountRegex().IsMatch(UntilNextFood().Match(text[(cocoa.Index + cocoa.Length)..]).Value);

    /// <summary>Behind a comma "100 % Kakao" can be cocoa powder.</summary>
    private static bool IsPureCocoa(string text, Match cocoa) =>
        PureShare().IsMatch(cocoa.Value) && text[..cocoa.Index].TrimEnd() is [.., ','];

    /// <summary>"70 % Kakao", "Kakao mind. 70 %", "Kakaoanteil", but not "20 % Kakaopulver".</summary>
    [GeneratedRegex("""
        \d+\s*(?:%|prozent)[\s(]*(?:(?:bio|edel|fairtrade)[\s-]*)?kakao(?:-?(?:trocken)?masse|-?anteil|-?gehalt|-?bestandteilen?)?\b(?!-)
        | \bkakao(?:-?(?:trocken)?masse)?[\s:(]*(?:(?:mindestens|mind\.?|min\.?|ca\.?)\s*)?(?<named>\d+)\s*(?:%|prozent)
        | (?<share>\bkakao-?(?:anteil|gehalt)\w*)
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CocoaContentRegex();

    [GeneratedRegex(@"(?<!\d)100\s*(?:%|prozent)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PureShare();

    /// <summary>What is done to a chocolate, unlike "gesiebt" and "entölt" to a powder.</summary>
    [GeneratedRegex(@"^[\s,.)]*(?:(?:fein|grob|in stücken|(?:klein)?gehackte?r?|geraspelt|gerieben|geschmolzen|zerkleinert)[\s,.)]*)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyCutUp();

    [GeneratedRegex(@"\d\s*(?:%|prozent)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnyShare();

    [GeneratedRegex(@"[,;(]|\s[-\u2013]\s", RegexOptions.CultureInvariant)]
    private static partial Regex PieceSeparator();

    [GeneratedRegex(@"\b(?:und|sowie|samt|plus|oder|bzw)\b|[+&/]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningCocoa();

    /// <summary>"<b>60 oder</b> 70 % Kakao", "<b>60-</b>70 %".</summary>
    [GeneratedRegex(@"\d+\s*%?\s*(?:oder|bis|[-/\u2013])\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RangeStart();

    /// <summary>All that may stand in front of the share in its own piece.</summary>
    [GeneratedRegex(@"^[\s:]*(?:(?:mit|von|aus|mindestens|mind\.?|min\.?|ca\.?|circa|etwa|über|rund|\d+\s*%?\s*(?:oder|bis|[-/\u2013]))[\s:]*)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadIn();

    [GeneratedRegex(@"^\s*(?:(?:ca\.?\s*)?[\d.,/½¼¾]+\s*(?:[km]?g|gramm|tafeln?|stück|riegel|rippen|packung|päckchen)?|(?:z\.?\s?b\.?|zum beispiel)\s.*|(?:zart|voll|halb|edel)bitter|dunkel|dunkle|bio|vegan|laktosefrei)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmountOnly();

    [GeneratedRegex(@"^(?:(?!\b(?:und|sowie|samt|plus|oder|mit)\b|\p{L}*(?:schok|schogg|[ck]o?uvert|zartbitter|edelbitter))[^,;+&/)])*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UntilNextFood();

    [GeneratedRegex(@"\p{L}*(?:schok|schogg|[ck]o?uvert|zartbitter|edelbitter)\p{L}*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChocolateWord();

    /// <summary>"70 % Kakao <b>Edelbitter-Schokolade</b>", but not "70 % Kakao <b>und</b> Schokolade".</summary>
    [GeneratedRegex(@"^(?:(?!\b(?:und|sowie|samt|plus|oder|mit)\b)[^,;(+&/])*(?:schok|schogg|[ck]o?uvert|zartbitter|edelbitter)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChocolateNext();
}
