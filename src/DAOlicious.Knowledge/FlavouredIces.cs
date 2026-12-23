using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Ice cream named after its flavour [ICE]: "Erdbeereis" reads "erdbeerfruchteis", so it may hold milk and egg
/// like any "Fruchteis" and the strawberry still counts. "Eis" alone may be ice cubes, and most words that end
/// in "eis" are no ice at all ("Reis", "Mais"), so only listed flavours are read. What is left out: sorbet and
/// "Wassereis" (no milk), and "Eiswürfel", "Eistee" behind a fruit. A space joins only a fruit in the form
/// that stands in front of another word ("Zitronen Eis"): "Minze Eis" and "Rum Eis" are drinks with ice.
/// "Fruchteis (Sorbet)" and "Erdbeereis-Sorbet" name one ice that is a sorbet; "Erdbeereis oder Sorbet" is a choice.
/// Any flavour in front of that keeps its milk: "Vanille-Eis (Sorbet)", "Vanille Erdbeer Eis (Sorbet)".
/// The shelf and the icon read the names through the twin in the ingest (<c>spellings.fold_flavoured_ice</c>).
/// </summary>
internal static partial class FlavouredIces
{
    private const string Front =
        @"(?<front>(?:(?<=\p{L})beer(?:en)?|beeren|fr(?:u|ü|ue)chte?|kirsch(?:en)?|mango|maracuja|passionsfrucht|ananas|bananen|zitronen|limetten|limonen" +
        "|orangen|mandarinen|clementinen|klementinen|grapefruit|pfirsich|aprikosen|marillen|nektarinen|apfel|birnen|quitten|pflaumen|zwetschgen" +
        @"|rhabarber|melonen|kiwi|feigen|granatapfel|trauben|holunder|cassis|litschi|guaven|papaya|dattel)(?:-|\s)?" +
        "|(?:kaffee|espresso|cappuccino|mokka|tiramisu|karamell?|caramel|toffee|nougat|cookies?|pfefferminz|minz|zimt|malaga|amarena|rosinen" +
        "|honig|ingwer|matcha|lebkuchen|marzipan|krokant|eierlikör|eierlikoer|mohn|lavendel)-?)";

    /// <summary>Ice cubes and iced tea behind the ice, on any gap: "Mango Eis (Würfel)", "Fruchteis-Tee".</summary>
    private const string CubesOrTee = @"(?:-|\s{1,3}|\s{0,3}\(\s{0,3})(?:würfeln?|wuerfeln?|tee)(?!\p{L})";

    [GeneratedRegex(
        Front + "eis(?!" + CubesOrTee + @")(?=(?:-(?!würfel|wuerfel|tee)|s?(?:kugel|becher|torte|kuchen|pulver)|$|[^\p{L}-]))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Name();

    [GeneratedRegex(@"(?<!\p{L})(?<kind>stracciatella|spaghetti)(?:-|\s)?eis(?=(?:-|s?(?:kugel|becher|torte|kuchen)|$|[^\p{L}-]))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MilkIce();

    /// <summary>"fruchteis" is an entry of its own, so its cubes and its tea need their one-word spelling.</summary>
    [GeneratedRegex(
        @"(?<=fr(?:u|ü|ue)chte?)eis(?:-|\s{1,3}|\s{0,3}\(\s{0,3})(?<kind>würfeln?|wuerfeln?|tee)(?!\p{L})(?:\s{0,3}\))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FruitCubesOrTee();

    /// <summary>
    /// The start of a fruit's name in front of <see cref="Front"/>. Listed, because any other word there may be a
    /// second flavour with milk ("Schokokirscheis").
    /// </summary>
    private const string FruitStart =
        "(?<fruit>(?:wild|wald|garten)?(?:erd|him|brom|heidel|blau|johannis|stachel|preisel|moos|cran|holunder|wald|sauer|süß|suess|blut|honig|wasser)?)";

    /// <summary>
    /// All that may stand in front of an ice a note turns into a sorbet: an amount and adjectives, which end in
    /// "-es" there ("gemischtes"). Any other word may be a second flavour and keeps the milk.
    /// </summary>
    private const string AmountAndAdjectives =
        @"(?<lead>^[\d\s.,/½¼¾⅓⅔–-]{0,12}(?:(?:g|kg|ml|cl|dl|l|liter|el|tl|kugeln?|becher|portion(?:en)?|packung(?:en)?|pck\.?)\s{1,3})?" +
        @"(?:(?!cookies)\p{L}{2,30}es\s{1,3}){0,3})";

    [GeneratedRegex(
        AmountAndAdjectives + "(?:" + FruitStart + Front + @"|(?:speise)?)eis(?:-(?:sorbet|wassereis)(?![\p{L}-])|\s{0,3}\(\s{0,3}(?:sorbet|wassereis)\s{0,3}\))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IceThatIsSorbet();

    [GeneratedRegex(
        @"(?<sorbet>(?:sorbet|wassereis)\s{0,3}\(\s{0,3})" + FruitStart + Front + @"eis\s{0,3}\)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SorbetOfAFlavour();

    public static string Respell(string text)
    {
        var settled = SorbetOfAFlavour().Replace(IceThatIsSorbet().Replace(text, "${lead}${fruit}${front}sorbet"), "${sorbet}${fruit}${front}sorbet)");
        return MilkIce().Replace(Name().Replace(FruitCubesOrTee().Replace(settled, "eis${kind}"), "${front}fruchteis"), "${kind}eis");
    }
}
