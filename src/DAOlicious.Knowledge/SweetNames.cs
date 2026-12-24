using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for sweets that are named after another food: chocolate drops, "Linsen" only by their shape
/// [SML], and "Mäusespeck", which is marshmallow [MSH]. Written apart, their last word reads as lentils or bacon.
/// </summary>
internal static partial class SweetNames
{
    /// <summary>
    /// "Schokolade" and "Kakao" are foods of their own, so only a hyphen or nothing joins them: "Schokolade Linsen"
    /// may be two foods. "Schoko - Linsen" and "Schoko, Linsen" always are. With more behind it, the parts of a name
    /// written apart stay as they are: "Schoko-Linsen-Kuchen" is baked with lentils. Biscuits and muffins hold the drops.
    /// </summary>
    [GeneratedRegex(@"(?:schoko(?:laden?)?|kakao)linse(?<plural>n)?|(?:schoko(?:laden)?(?:[-\u2010\u2011\u00AD]|\s)|(?:schokolade|kakao)[-\u2010\u2011\u00AD])linse(?<plural>n)?(?:(?![\p{L}\p{Pd}\u00AD])|(?=[-\u2010\u2011\u00AD]?(?:pl(?:ä|ae)tzchen|keks|cookie|guetzli|muffin)))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChocolateDrops();

    [GeneratedRegex(@"m(?:ä|ae|a)use(?:[-\u2010\u2011\u00AD]|\s)?speck", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MarshmallowBacon();

    public static string Respell(string text) =>
        MarshmallowBacon().Replace(ChocolateDrops().Replace(text, "schokolinse${plural}"), "mäusespeck");

    /// <summary>The name as the histamine list knows it: the drops are rated as the chocolate they are made of.</summary>
    public static string AsListed(string name) =>
        MarshmallowBacon().Replace(ChocolateDrops().Replace(name, "schokolade"), "mäusespeck");
}
