using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the many names of a plant cream or milk, so the dairy word in them brings no
/// milk: "Mandel-Sahne", "Mandelrahm" and "Mandel-Schlagobers" all read "Mandel" plus
/// <see cref="Cream"/>, which traits.json knows as an entry without traits, and "Hafer-Milch"
/// reads "Hafermilch". What the plant itself carries (nuts, soy, gluten) stays.
/// Only a plant right in front of the dairy word, in the same word or joined by a hyphen, and only
/// where the name ends there: "Hafer, Sahne" and "Sahne mit Hafer" are two foods, and
/// "Mandel-Sahne-Sauce" or "Mandelsahne Torte" may be made with dairy cream. After a space only
/// words known not to name a dish may follow, because an unknown one that keeps the milk is the
/// safe mistake. Plants that rather flavour or accompany dairy cream (hazelnut, peas) are not
/// listed, so those keep the milk.
/// </summary>
internal static partial class PlantCreams
{
    /// <summary>The word every plant cream ends in after <see cref="Respell"/>.</summary>
    public const string Cream = "pflanzensahne";

    private const string Hyphen = @"[-\u2010\u2011]";

    private const string NoDish =
        "(?:oder|und|bzw|alternativ|ersatzweise|statt|anstatt|anstelle|zum|zur|für|mit|ohne|aus|von|vom|nach|als|wie|in|im|z|ca"
        + @"|\p{L}+frei|vegan\p{L}*|pflanzlich\p{L}*|bio|natur|nature|light|barista|cuisine|(?:un)?gesü(?:ß|ss)t\p{L}*"
        + @"|kalt|warm|lauwarm|gekühlt|geschlagen|aufgeschlagen|aufschlagbar|steif)(?![\p{L}-])";

    [GeneratedRegex(
        $@"(?<=(?<!\p{{L}}|{Hyphen})(?:bio{Hyphen})?)(?:(?<plant>hafer|soja|reis|mandel|kokos)(?:(?<=kokos)nuss)?|(?<plant>cashew|dinkel|hanf)|pflanzen){Hyphen}?"
        + $@"(?:(?:schlag|koch|sprüh|kaffee|saucen|pflanzen)?(?:sahne|rahm|obers)|(?<milk>milch))(?!\p{{L}}|{Hyphen}|\s+(?!{NoDish})\p{{L}})",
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

    /// <summary>
    /// True when the name's last word is a plant cream or milk; <paramref name="plant"/> is empty
    /// when it does not say which plant ("Pflanzenrahm"). A number behind it ("Soja-Sahne 7%") is no word.
    /// </summary>
    public static bool IsLastWord(string name, out string plant)
    {
        var last = Name().Matches(name).LastOrDefault(m => !name.Skip(m.Index + m.Length).Any(char.IsLetter));
        plant = last?.Groups["plant"].Value ?? string.Empty;
        return last is not null;
    }
}
