using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Dishes and products of the wild hare and the wild birds ("Wildhasenterrine", "Pastete von der Wildgans", "Wildhasenpfeffer").
/// The animal is certain, but not what else is in them, so its entry does not answer for the other allergens.
/// </summary>
internal static partial class WildGameProducts
{
    /// <param name="key">The key of the trait entry.</param>
    /// <param name="name">The canonical name the entry was found in.</param>
    public static bool LeavesOpen(string key, string name) =>
        (key == Pepper ? PepperStew().IsMatch(name) : Animal().IsMatch(key)) && (Dish().IsMatch(name) || Compound().Matches(name).Any(m => !Cut().IsMatch(m.Groups["rest"].Value)));

    /// <summary>In "Wildhasen-Pfeffer" the spice is found next to the hare, and it is not all there is in the stew.</summary>
    private const string Pepper = "pfeffer";

    private const string Animals = "(?>wildhasen?|feldhasen?|wildtauben?|ringeltauben?|wildg(?:ans|änsen?|aensen?))";

    [GeneratedRegex($"^{Animals}(?:eintopf)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Animal();

    [GeneratedRegex($@"(?<!\p{{L}}){Animals}(?<rest>\p{{L}}+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Compound();

    /// <summary>An allow list on purpose: any other compound may be a dish.</summary>
    [GeneratedRegex("""
        ^(?:(?:ober|unter)?(?:keule|schenkel|schulter)n?|brust|brüste|brüstchen|brüstli|(?:brust|rücken|innen)?filets?|rücken|läufe?n?|lauf|hals|hälse
        |fleisch|braten|ragout|gulasch|geschnetzeltes|schnitzel|steaks?|medaillons?|kotelette?n?s?|plätzli|hack(?:fleisch)?|stücke?n?|teile?n?
        |leber|lebern|herz(?:en)?|mägen|magen|klein|karkassen?|knochen)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Cut();

    [GeneratedRegex(@"hasen-pfeffer(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PepperStew();

    /// <summary>A dish written apart from the animal; "Pfeffer" behind a space may be the spice.</summary>
    [GeneratedRegex("""
        (?:past(?:ete|etchen)n?|terrinen?|rillettes?|parfait|mousse|galantine|pâté|suppen?|br(?:ü|ue)hen?|fonds?|sauc?en?|so(?:ß|ss)en?|jus|eint(?:o|ö)pfe?|burger|buletten?|frikadellen?
        |kuchen|strudel|aufl(?:a|ä)ufe?|pfanne|curry|confit|sülzen?|aspik|w(?:u|ü)rste?|salami|schinken|ravioli|knödel|hasen-pfeffer)(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Dish();
}
