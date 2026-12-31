using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Dishes whose name says how they are coated: a "Wiener Schnitzel" is turned in flour, egg and crumbs [BRD], a
/// "Pariser" in flour and egg, and fish "Müllerin Art" is floured and fried in butter. The text gets the word for it.
/// </summary>
internal static partial class BreadedDishes
{
    private const string City = "(?:wiener|pariser|m(?:ü|ue)nch(?:e)?ner|mail(?:ä|ae)nder|holsteiner)";

    public static string Respell(string text)
    {
        var floured = MillersWife().Replace(text, " mit Mehl und Butter");
        return Plain().IsMatch(floured)
            ? floured
            : InTheStyleOf().Replace(NamedAfterACity().Replace(floured, "${cut} eipaniert"), "${cut} eipaniert");
    }

    [GeneratedRegex(@"(?<!\p{L})" + City + @"[\s-]*(?<cut>\p{L}*schnitzel(?:n|chen)?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedAfterACity();

    [GeneratedRegex(@"(?<cut>schnitzel(?:n|chen)?)\s+(?:nach\s+)?" + City + @"[\s-]+art(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InTheStyleOf();

    [GeneratedRegex(@"[\s,]+(?:nach\s+|(?:à|a)\s+la\s+)?(?:m(?:ü|ue)llerin(?:nen)?(?:[\s-]*art)?|meuni(?:è|e)re)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MillersWife();

    [GeneratedRegex(@"(?<!\p{L})(?:unpaniert|(?:nicht|ohne|un-)\s*pan(?:iert|ade|ierung)|naturs?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Plain();
}
