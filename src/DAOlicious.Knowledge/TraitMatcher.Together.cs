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
    /// Positions of the spaces in the folded text that stand for more than white space or one
    /// hyphen (also a typographic one or an unspaced en dash) in the line: "+", "&amp;", a comma,
    /// a bracket, a number, a spaced dash.
    /// </summary>
    private static List<int> LooseGaps(string written) => GapsAt(LooseRegex(), written);

    /// <summary>Positions of the spaces in the folded text that stand for a match of <paramref name="separator"/> in the line.</summary>
    private static List<int> GapsAt(Regex separator, string written)
    {
        var gaps = new List<int>();
        var offset = 0;
        foreach (var piece in separator.Split(written).Select(Fold).Where(p => p.Length > 0))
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
