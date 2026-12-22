using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the many names of a plant cream or milk, so the dairy word in them brings no
/// milk: "Mandel-Sahne", "Mandelrahm" and "Mandel-Schlagobers" all read "Mandel" plus
/// <see cref="Cream"/>, which traits.json knows as an entry without traits, and "Hafer-Milch"
/// reads "Hafermilch". What the plant itself carries (nuts, soy, gluten) stays.
/// Only a plant right in front of the dairy word, in the same word or joined by a hyphen, and only
/// where the name ends there: "Hafer, Sahne" and "Sahne mit Hafer" are two foods, and
/// "Mandel-Sahne-Sauce" or "Mandelsahne-Torte" may be made with dairy cream. Plants that rather
/// flavour or accompany dairy cream (hazelnut, peas) are not listed, so those keep the milk.
/// </summary>
internal static partial class PlantCreams
{
    /// <summary>The word every plant cream ends in after <see cref="Respell"/>.</summary>
    public const string Cream = "pflanzensahne";

    [GeneratedRegex(
        @"(?<=(?<![\p{L}-])(?:bio-)?)(?:(?<plant>hafer|soja|reis|mandel|kokosnuss|kokos|cashew|dinkel|hanf)|pflanzen)-?"
        + @"(?:(?:schlag|koch|sprüh|kaffee|saucen)?(?:sahne|rahm|obers)|(?<milk>milch))(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    /// <summary>The text with every plant cream and plant milk in its one spelling.</summary>
    public static string Respell(string text) => Name().Replace(text, m =>
        (m.Groups["plant"].Value, m.Groups["milk"].Success) switch
        {
            ("", true) => "pflanzenmilch",
            (var plant, true) => plant + "milch",
            (var plant, false) => plant + Cream,
        });
}
