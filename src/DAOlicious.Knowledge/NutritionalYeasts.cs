using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the many names of nutritional yeast [NYE], so the rating and the allergens
/// always see the same food: "Hefe-Flocken", "Nähr-Hefe", "Edelhefe-Würzflocken" and "Nutritional
/// Yeast Flakes" all read "Hefeflocken". A name that says the yeast grew on molasses only reads
/// "Melassehefeflocken", which holds no grain. The name must end there: "Nährhefeextrakt" and
/// "Edelhefe-Extrakt" are yeast extract, "Edelhefebrand" is a spirit. A bare "Hefepulver" is
/// baking yeast and stays.
/// </summary>
internal static partial class NutritionalYeasts
{
    /// <summary>
    /// Any gaps and dashes: the histamine lookup drops them all, so a spelling this misses
    /// ("Hefe - Flocken") would be rated without ever naming its gluten.
    /// </summary>
    private const string Join = @"[\s\p{Pd}\u00AD\u2212]*";

    /// <summary>One gap or one hyphen: in "Melasse - Hefeflocken" the dash separates two foods.</summary>
    private const string MolassesJoin = @"(?:\s+|[\u002D\u2010\u2011])?";

    private const string Flakes = $"(?:{Join}(?:würz|wuerz)?flocken?)";

    private const string German =
        $"(?:(?:edel|nähr|naehr|würz|wuerz){Join}hefe(?:{Flakes}|{Join}pulver)?|hefe{Flakes})";

    private const string English = $"(?:nutritional{Join}yeast(?:{Join}(?:flakes?|powder))?|yeast{Join}flakes?)";

    [GeneratedRegex(
        $@"(?<!\p{{L}})(?:bio)?(?<molasses>melasse{MolassesJoin})?(?:{German}|{English})(?!\p{{L}}|{Join}extra[kc]t)"
        + @"(?<molasses>\s+(?:auf|aus)\s+melasse(?:basis)?(?!\p{L}))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    /// <summary>The text with every nutritional yeast in its one spelling.</summary>
    public static string Respell(string text) =>
        Name().Replace(text, m => m.Groups["molasses"].Success ? "melassehefeflocken" : "hefeflocken");
}
