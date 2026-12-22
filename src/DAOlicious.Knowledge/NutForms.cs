using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the shapes a nut is sold in. Kernels, pieces, slivers and flakes are the nut
/// itself, but German writes them as compounds whose last part is no food of its own
/// ("Haselnuss|kerne", "Mandel|blättchen"), so without this they miss the nut's swaps and its
/// place on the histamine list. Ground nuts ("Pistazien|mehl", "Mandel|griess") would even take
/// the wheat of the last part. One rule instead of an entry per nut and shape.
///
/// The name has to end after the shape: "Mandelsplitterschokolade" and "Mandelblättchen-Kruste"
/// are foods of their own.
/// </summary>
internal static partial class NutForms
{
    private const string Hyphen = @"[-\u2010\u2011]?";
    private const string Half = "h(?:ä|ae)lften?";

    private const string Cut =
        $"kern(?:e|en)?|st(?:ü|ue)ck(?:e|en|chen|li)?|(?:bl|pl)(?:ä|ae)ttchen|bl(?:ä|ae)tter|stift(?:e|en|chen|li)?|splittern?|scheiben?|bruch|{Half}";

    [GeneratedRegex(
        $@"(?<nut>nuss|nuß|mandel|cashew|pistazie|pekan|pecan|macadamia)n?{Hyphen}(?:kern)?(?:(?<ground>mehl|grie(?:ß|ss)|schrot)|(?<half>{Half})|{Cut})(?!\p{{L}}|[-\u2010\u2011])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    /// <summary>Nuts whose flour has its own entry in traits.json, with swaps for ground nuts only.</summary>
    [GeneratedRegex(@"(?:(?<!erd)mandel|haselnuss|haselnuß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasFlourEntry();

    /// <summary>Halves of a walnut are often counted, so they keep an entry with half the weight.</summary>
    [GeneratedRegex(@"(?:wal|baum)nu(?:ss|ß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasHalfEntry();

    /// <summary>The text with every shape of a nut read as the entry traits.json has for it.</summary>
    public static string Respell(string text) => Shape().Replace(text, m =>
    {
        var upToNut = text[..(m.Groups["nut"].Index + m.Groups["nut"].Length)];
        var nut = m.Groups["nut"].Value;
        return (m.Groups["ground"].Success, m.Groups["half"].Success) switch
        {
            (true, _) when HasFlourEntry().IsMatch(upToNut) => nut + "mehl",
            (_, true) when HasHalfEntry().IsMatch(upToNut) => nut + "hälfte",
            _ => nut,
        };
    });

    /// <summary>
    /// The nut a name ends in without its shape ("gehackte haselnusskerne" → "gehackte haselnuss"),
    /// for the histamine list, which rates the nut and not its cut. null when there is no shape.
    /// </summary>
    public static string? WithoutShape(string name)
    {
        var last = Shape().Matches(name).LastOrDefault(m => m.Index + m.Length == name.TrimEnd().Length);
        return last is null ? null : name[..(last.Groups["nut"].Index + last.Groups["nut"].Length)];
    }
}
