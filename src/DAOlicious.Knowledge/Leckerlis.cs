using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for Swiss Leckerli [LKB]: "Läckerli" and "Leckerly" read "leckerli", and the word that
/// names another kind joins it ("Haselnuss-Läckerli" reads "haselnussleckerli"), so traits.json needs
/// one entry per kind. "Basler" is dropped: Leckerli without a kind are those of Basel, and joined to the
/// word it would read as an unknown filling. Only one gap or hyphen joins: "Haselnuss, Leckerli" and "Haselnuss - Leckerli" stay two foods.
/// </summary>
internal static partial class Leckerlis
{
    [GeneratedRegex(
        @"(?:(?:basler|(?<kind>haselnuss|honig|berner)|(?<zurich>zürcher|zuercher|züri|zueri))(?:-|\s)?)?l(?:e|ä|ae)ckerl[iy](?:s?(?:-|\s)?(?<spice>gewürz|gewuerz))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    public static string Respell(string text) =>
        Name().Replace(text, m => (m.Groups["zurich"].Success ? "zürcher" : m.Groups["kind"].Value)
            + (m.Groups["spice"].Success ? "leckerligewürz" : "leckerli"));
}
