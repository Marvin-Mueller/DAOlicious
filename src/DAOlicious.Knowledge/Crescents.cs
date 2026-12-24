using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Hörnchen" are pasta or a pastry. The written line does not tell, but the recipe often does: the ingest then
/// rates them as "hörnchennudeln" or "frühstückshörnchen" (ingest, crescents.py).
/// </summary>
internal static partial class Crescents
{
    /// <summary>Key of the two entries in traits.json, folded.</summary>
    public const string Key = "hoernchen";

    /// <summary>First parts that only a pastry has, folded. Wholemeal, spelt or spinach crescents may be pasta.</summary>
    public static readonly IReadOnlyList<string> PastryParts =
    [
        "nuss", "mandel", "marzipan", "pistazien", "mohn", "schoko", "schokoladen", "schoggi", "nougat", "nugat",
        "vanille", "zimt", "marmeladen", "konfitueren", "apfel", "quark", "topfen", "butter", "laugen", "hefe", "teig",
        "plunder", "schinken", "fruehstuecks",
    ];

    /// <summary>The written line with the word the recipe settled, so that name and line say the same.</summary>
    public static string AsSettled(string canonicalName, string rawText) =>
        SettledName().Match(canonicalName) is { Success: true } name ? Bare().Replace(rawText, name.Value) : rawText;

    [GeneratedRegex("^(?:hörnchennudeln|frühstückshörnchen)$", RegexOptions.CultureInvariant)]
    private static partial Regex SettledName();

    [GeneratedRegex(@"(?<![\p{L}\p{Pd}])hörnchen(?![\p{L}\p{Pd}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bare();
}
