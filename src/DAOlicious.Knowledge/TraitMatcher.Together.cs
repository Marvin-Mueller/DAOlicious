using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Names of several words that take something away from the dish they start with. A
/// "Pulled-Pork-Sauce" holds no meat, but "Pulled Pork + Sauce" is the meat with a sauce. Folding
/// turns both into the same text, so an entry marked <see cref="TraitEntry.Together"/> needs the
/// line as written.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>True unless the key must stand together and the line separates its words.</summary>
    private static bool StandsTogether(TraitEntry entry, int start, List<int> gaps) =>
        !entry.Together || !gaps.Exists(g => start < g && g < start + entry.Key.Length);

    /// <summary>
    /// Where the letters start that a match keeps from every shorter entry. A sauce named after a dish keeps
    /// its whole name, so the dish is not in it. When another word follows that is neither a form of the
    /// product nor how it is made, the line may be a dish with that sauce ("Köttbullar Sauce Kartoffeln"):
    /// then the sauce keeps only its own last letters, and the dish in front counts as well.
    /// </summary>
    private static int ClaimStart(TraitEntry entry, string text, int start, List<int> gaps)
    {
        var end = start + entry.Key.Length;
        return !entry.EndsName || ProductTailRegex().IsMatch(NameBehind(text, end, gaps)) ? start : end - ShortestProduct;
    }

    /// <summary>"Rub" and "Dip" are the shortest product words an entry with <see cref="TraitEntry.EndsName"/> ends in.</summary>
    private const int ShortestProduct = 3;

    [GeneratedRegex(
        @"\A[ns]?(?: ?(?:pulver|paste|mix|mischung|basis|ansatz|konzentrat|granulat|wuerfel|fix|zubereitung|bio|tk|instant|light|art|style|(?:[a-z]+frei|vegan|vegetarisch|fertig|mild|scharf|wuerzig|rauchig|suess|cremig|hell|dunkel|warm|kalt|heiss|fein|grob|frisch|trocken|klassisch|schwedisch|japanisch|gekauft|(?:selbst|haus) ?gemacht)(?:e[mnrs]?)?))*\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex ProductTailRegex();

    /// <summary>
    /// Positions of the spaces in the folded text that stand for more than white space or one
    /// hyphen (also a typographic one or an unspaced en dash) in the line: "+", "&amp;", a comma,
    /// a bracket, a number, a spaced dash.
    /// </summary>
    private static List<int> LooseGaps(string written)
    {
        var gaps = new List<int>();
        var offset = 0;
        foreach (var piece in LooseRegex().Split(written).Select(Fold).Where(p => p.Length > 0))
        {
            offset += piece.Length;
            gaps.Add(offset);
            offset++;
        }

        return gaps;
    }

    [GeneratedRegex(@"(?!(?:\s+|[-\u2010\u2011\u2013])[\p{L}\p{M}])[^\p{L}\p{M}]+", RegexOptions.CultureInvariant)]
    private static partial Regex LooseRegex();
}
