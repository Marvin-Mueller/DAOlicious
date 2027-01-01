using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Dishes whose name says how they are coated: a "Wiener Schnitzel" is turned in flour, egg and crumbs [BRD], a
/// "Pariser" in flour and egg, and fish "Müllerin Art" is floured and fried in butter. The text gets the word for it.
/// </summary>
internal static partial class BreadedDishes
{
    /// <summary>Key of traits.json, like the two below.</summary>
    private const string WithCheese = "kaeseeipaniert";
    private const string WithMustard = "senfeipaniert";
    private const string Holstein = "holsteingarnitur";

    private const string City = "(?<city>wiener|pariser|m(?:ü|ue)nch(?:e)?ner|mail(?:ä|ae)nder|holsteiner)";

    private const string Cut = @"\p{L}*schnitzel(?:n|chen)?";

    /// <summary>What may stand between the cut and its style: marks and a weight ("4 Schnitzel à 150 g, Wiener Art").</summary>
    private const string Between = @"(?:[^\p{L}]|(?<!\p{L})(?:à|a|je|ca|etwa|k?g|gramm)(?!\p{L}))*";

    private const string PlainWord = @"(?:unpaniert|(?:nicht|ohne|un-)\s*pan(?:iert|ade|ierung)|naturs?)";

    public static string Respell(string text)
    {
        var named = NamedAfterACity().Replace(
            MillersWife().Replace(text, " mit Mehl und Butter"),
            m => m.Groups["cut"].Value + " " + Coating(m.Groups["city"].Value));
        return Style().Replace(named, m => CutInFront().IsMatch(named[..m.Index]) ? Coating(m.Groups["city"].Value) : m.Value);
    }

    /// <summary>Whether the entry is a style with cheese, mustard or anchovies, whose histamine the name of the meat says nothing about.</summary>
    public static bool LeavesHistamineOpen(TraitEntry entry) => entry.Key is WithCheese or WithMustard or Holstein;

    private static string Coating(string city) => char.ToUpperInvariant(city[0]) switch
    {
        // Mustard and horseradish under the crumbs.
        'M' when city.Contains("nch", StringComparison.OrdinalIgnoreCase) => WithMustard,
        // Parmesan in the egg or the crumbs.
        'M' => WithCheese,
        // A fried egg and anchovies on top, the meat plain or breaded.
        'H' => Holstein,
        _ => "eipaniert",
    };

    /// <summary>Only a plain word right next to the cut counts: "mit Naturreis" says nothing about the coating.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?=[wpmh])(?<!(?<!\p{L})" + PlainWord + @"(?:e[mnrs]?)?\s+)" + City + @"[\s-]*(?<cut>" + Cut + @")(?!\p{L})(?!\s+" + PlainWord + @"(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedAfterACity();

    [GeneratedRegex(@"(?<!\p{L})(?:(?:nach|(?:à|a)\s+la)\s+)?(?:" + City + @"[\s-]+art|(?<city>holstein))(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Style();

    /// <summary>Asked only in front of a style and read from there backwards, so a long line stays quick.</summary>
    [GeneratedRegex(Cut + Between + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft)]
    private static partial Regex CutInFront();

    [GeneratedRegex(@"(?:(?<=\()|(?<![\s,""„“”»«'])[\s,""„“”»«']+)(?:nach\s+|(?:à|a)\s+la\s+)?(?:m(?:ü|ue)llerin(?:nen)?(?:[\s-]*art)?|meuni(?:è|e)re)(?!\p{L})[""“”»«']?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MillersWife();
}
