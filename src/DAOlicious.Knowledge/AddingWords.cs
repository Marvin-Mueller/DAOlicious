using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Müsli ohne Zucker <b>inkl.</b> Nüsse": behind an "ohne" these words add a food just as "mit" does,
/// so they are read as "mit" and everything that ends an exclusion there holds for them too. In front of
/// an "ohne" they stay as written. Every way to write "mit oder ohne" becomes "mit/ohne": the food behind it
/// depends on the product, and without the "oder" the line is not read as two foods to choose from.
/// </summary>
internal static partial class AddingWords
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>What every "mit oder ohne" is written as.</summary>
    public const string OptionalMark = "mit/ohne";

    /// <summary>
    /// "auf veganer Basis" says how the food is made, "auf Zimmertemperatur", "auf Vorrat" and "auf der Haut
    /// gebraten" how it is kept or cooked; none adds a food.
    /// </summary>
    internal const string OnNoFood =
        @"auf\s+(?:(?:\p{L}+\s+)?(?:\p{L}+-?frei|vegan|vegetarisch|pflanzlich)e[rn]?\s+(?:basis|art|weise)"
        + @"|(?:\p{L}*temperatur|vorrat|lager|wunsch|bedarf|anfrage|bestellung|eis|(?:de[rmn]|die|das)\s+(?:haut(?:seite)?|grill|punkt|herd|\p{L}*blech|\p{L}*brett|teller|knochen))(?![\p{L}-]))";

    /// <summary>The words themselves, as a pattern.</summary>
    public const string Pattern =
        @"(?:in[kc]l(?:usive)?|einschl(?:ie(?:ß|ss)lich)?|zzgl|zuz(?:ü|ue)glich|plus|(?:mit)?samt|nebst|dazu|auf)(?![\p{L}-])\.?";

    /// <summary>
    /// "plus etwas für die Form" and "plus 1 EL zum Einfetten" are more of the same food. The parser cuts the purpose
    /// off the name, so "plus extra" at its end is that too.
    /// </summary>
    private const string MoreOfIt =
        @"\s*(?:(?:etwas|mehr|extra)(?:\s+(?:mehr|extra))?|\d[\d.,/]*(?:\s*(?:[ET]L|(?:ess|tee)l(?:ö|oe)ffel|k?g|gramm|[mcd]?l|st(?:ü|ue)ck(?:e|chen)?|prisen?|msp|messerspitzen?)\.?)?)"
        + @"(?:\s+(?:f(?:ü|ue)r|zu[mr])(?:\s+\p{L}+){1,2})?\s*(?:[,()]|\z)";

    /// <summary>How a food is cut, behind its "in": "in Scheiben", "in feinen Würfeln", "im Stück".</summary>
    internal const string Shape =
        @"(?:\s+\p{L}+e[nmr]?)?\s+(?:scheib(?:en|chen)|st(?:ü|ue)ck(?:en?|chen)?|w(?:ü|ue)rfel(?:n|chen)?|streifen|ringen?|spalten|stiften?|h(?:ä|ae)lften|vierteln?|r(?:ö|oe)schen)(?!\p{L})";

    /// <summary>The text with every adding word behind an "ohne" as "mit".</summary>
    public static string Respell(string text)
    {
        var respelled = WithOrWithout().Replace(text, OptionalMark + " ");
        return Without().Match(respelled) is { Success: true } without
            ? respelled[..without.Index] + Adding().Replace(respelled[without.Index..], "mit")
            : respelled;
    }

    /// <summary>What a food is made of ("hartweizenbasis" → "hartweizen"); null for any other name.</summary>
    public static string? BaseIn(string name) =>
        MadeOf().Match(name) is { Success: true } made ? made.Groups["food"].Value : null;

    [GeneratedRegex(@"^(?<food>\p{L}{3,}?)s?-?basis$", Options)]
    private static partial Regex MadeOf();

    [GeneratedRegex(@"(?<!\p{L})(?:mit\s*(?:/|&|(?:oder|und|bzw\.?)(?!\p{L}))\s*ohne|ohne\s*(?:/|&|(?:oder|und|bzw\.?)(?!\p{L}))\s*mit)\s+", Options)]
    private static partial Regex WithOrWithout();

    [GeneratedRegex(@"(?<!\p{L})ohne(?!\p{L})", Options)]
    private static partial Regex Without();

    /// <summary>A food has to follow: "Müsli ohne Zucker Plus" is a brand.</summary>
    [GeneratedRegex(
        @"(?<![\p{L}-])(?!" + OnNoFood + @")" + Pattern + @":?(?=\s*[\p{L}\d])(?!" + MoreOfIt + ")",
        Options)]
    private static partial Regex Adding();
}
