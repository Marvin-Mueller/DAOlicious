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
/// listed, so those keep the milk; "Haselnussmilch" in one word is a drink and has its own entry.
/// </summary>
internal static partial class PlantCreams
{
    /// <summary>The word every plant cream ends in after <see cref="Respell"/>.</summary>
    public const string Cream = "pflanzensahne";

    private const string Hyphen = @"[-\u2010\u2011]";

    /// <summary>Words that only describe the product, so the name before them is still its last food.</summary>
    private const string Describing =
        @"(?:\p{L}+frei|vegan\p{L}*|pflanzlich\p{L}*|bio|natur|nature|light|barista|cuisine|(?:un)?gesü(?:ß|ss)t\p{L}*"
        + @"|kalt|warm|lauwarm|gekühlt|geschlagen|aufgeschlagen|aufschlagbar|steif)(?![\p{L}-])";

    private const string NoDish =
        "(?:(?:oder|und|bzw|alternativ|ersatzweise|statt|anstatt|anstelle|zum|zur|für|mit|ohne|aus|von|vom|nach|als|wie|in|im|z|ca)"
        + $@"(?![\p{{L}}-])|{Describing})";

    /// <summary>"7% Fett" is the plant's own fat; read on its own, the word asks for butter.</summary>
    private const string FatContent = @"(?:,?\s*\d+(?:[.,]\d+)?\s*%\s*fett(?:gehalt|anteil)?(?![\p{L}-]))?";

    [GeneratedRegex(
        $@"(?<=(?<!\p{{L}}|{Hyphen})(?:bio{Hyphen})?)(?:(?<plant>hafer|soja|reis|mandel|kokos)(?:(?<=kokos)nuss)?|(?<plant>cashew|dinkel|hanf)|pflanzen){Hyphen}?"
        + $@"(?:(?:schlag|koch|sprüh|kaffee|saucen|pflanzen)?(?:sahne|rahm|obers)|(?<milk>milch))(?!\p{{L}}|{Hyphen}|\s+(?!{NoDish})\p{{L}}){FatContent}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    [GeneratedRegex(@"^(?:\P{L}*(?<!\p{L})" + Describing + @")*\P{L}*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DescribingWordsOnly();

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
    /// when it does not say which plant ("Pflanzenrahm"). Numbers and describing words behind it ("Soja-Sahne 7%", "Hafer-Milch barista") do not count.
    /// </summary>
    public static bool IsLastWord(string name, out string plant)
    {
        var last = Name().Matches(name).LastOrDefault(m => DescribingWordsOnly().IsMatch(name[(m.Index + m.Length)..]));
        plant = last?.Groups["plant"].Value ?? string.Empty;
        return last is not null;
    }
}
