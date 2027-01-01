using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// English nut and seed butters hold no butter: "Peanut Butter" is read as "Erdnussbutter". Real butter with a taste
/// ("Garlic Butter", "Lemon Butter") stays butter, and so does "Pistazienbutter", which German uses for both.
/// </summary>
internal static partial class EnglishNutButters
{
    private static readonly Dictionary<string, string> German = new(StringComparer.OrdinalIgnoreCase)
    {
        ["peanut"] = "erdnussbutter",
        ["almond"] = "mandelbutter",
        ["cashew"] = "cashewbutter",
        ["hazelnut"] = "haselnussbutter",
        ["walnut"] = "walnussmus",
        ["pistachio"] = "pistazienmus",
        ["macadamia"] = "macadamiamus",
        ["pecan"] = "pekannussmus",
        ["nut"] = "nussmus",
        ["sesame"] = "sesampaste",
        ["tahini"] = "tahini",
        ["sunflower"] = "sonnenblumenkernmus",
        ["pumpkin"] = "kürbiskernmus",
        ["coconut"] = "kokosmus",
        ["cocoa"] = "kakaobutter",
        ["shea"] = "sheabutter",
    };

    /// <summary>What the words for a sweet begin with in traits.json.</summary>
    public const string SweetWord = "naschwerk";

    public static string Respell(string text) =>
        NutButter().Replace(text, m => German[m.Groups["nut"].Value] + Sweet(m.Groups["sweet"].Value.ToUpperInvariant()));

    /// <summary>
    /// What a sweet made with the nut butter holds besides: the milk of the chocolate, the ice cream or the dough. Words
    /// of their own, because the swaps of a chocolate or a butter do not fix a bought sweet.
    /// </summary>
    private static string Sweet(string name) => name switch
    {
        "" => string.Empty,
        _ when name.StartsWith("ICE", StringComparison.Ordinal) => " " + SweetWord + "eis",
        _ when name.StartsWith("PRETZEL", StringComparison.Ordinal) || name.StartsWith("COOKIE", StringComparison.Ordinal) => " " + SweetWord + "gebaeck",
        _ => " " + SweetWord + "schokolade",
    };

    [GeneratedRegex(
        @"(?<!\p{L})(?<nut>peanut|almond|cashew|hazelnut|walnut|pistachio|macadamia|pecan|nut|sesame|tahini|sunflower|pumpkin(?=[\s-]*seed)|coconut|cocoa|shea)(?:[\s-]*seed)?[\s-]*butter(?:[\s-]*(?<sweet>cups?|chips?|bars?|cand(?:y|ies)|fudge|ice[\s-]*cream|pretzels?|cookies?))?(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NutButter();
}
