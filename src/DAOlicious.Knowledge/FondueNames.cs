using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for names that hold the word of a cheese dish or a biscuit, but neither cheese nor biscuit [FON]:
/// a fondue chinoise or bourguignonne is meat cooked in broth or oil, fondue meat and broth are what goes with it,
/// and a spice mix is named after the dish it seasons. Every other name keeps the strict reading of "fondue",
/// "raclette" and "spekulatius": a sauce for fondue chinoise often holds milk.
/// </summary>
internal static partial class FondueNames
{
    /// <summary>What the dishes read as, entries of their own in traits.json; no page writes these words.</summary>
    private const string InBroth = "bruehfonduegericht";
    private const string InOil = "fettfonduegericht";
    private const string OfMeat = "fleischfonduegericht";

    private const string CheeseSpice = "raclettegewuerz";
    private const string BiscuitSpice = "spekulatiusgewuerz";

    /// <summary>The name ends here: a hyphen or a sauce behind it makes another food of it.</summary>
    private const string DishEnds = @"(?![\p{L}-]|[-\s]*\p{L}*(?:sau?cen?|so(?:ss|ß)en?|dips?|dressings?)(?!\p{L}))";

    private const string FoodEnds = @"(?![\p{L}-])";

    private const string Chinoise = @"(?:fondue[-\s]?(?:(?:à|a)[-\s]la[-\s])?chinoi(?:se|s)|(?:chinesische|asiatische)[sn]?\s(?:fleisch)?fondue)";
    private const string Bourguignonne = @"fondue[-\s]?(?:(?:à|a)[-\s]la[-\s])?(?:bourguignon(?:ne)?|bourgignon(?:ne)?|bourguignone|bourgignone)";

    private const string Animals =
        "rind(?:er|s|fleisch)?|kalb(?:s|fleisch|sfleisch)?|schwein(?:e|efleisch|s)?|lamm(?:fleisch)?|wild(?:fleisch)?|h(?:ä|ae)hnchen(?:fleisch)?|h(?:ü|ue)hner(?:fleisch)?|poulet(?:fleisch)?|puten(?:fleisch)?|truten(?:fleisch)?|gefl(?:ü|ue)gel(?:fleisch)?";

    /// <summary>What a line is bought for is not in it: "Rindfleisch für Fondue Chinoise".</summary>
    [GeneratedRegex(
        $@"(?<=(?<!\p{{L}})f(?:ü|ue)r\s(?:(?:das|die|ein|eine)\s)?)(?:{Chinoise}|{Bourguignonne}|(?:br(?:ü|ue)h|fleisch|fett|(?:ö|oe)l)-?fondue){FoodEnds}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Purpose();

    [GeneratedRegex(
        $@"(?<!\p{{L}})(?:(?:{Chinoise}|{Bourguignonne}|fondue|raclette)-?(?<what>fleisch|br(?:ü|ue)he|bouillon){FoodEnds}"
        + $@"|(?:(?<broth>{Chinoise}|br(?:ü|ue)h-?fondue)|(?<oil>{Bourguignonne}|(?:fett|(?:ö|oe)l)-?fondue)|(?<animal>{Animals})-?fondue|(?<meat>fleisch-?fondue)){DishEnds})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Meal();

    /// <summary>
    /// Only a hyphen or one word joins them: "Raclette Gewürz" may be two foods. With more behind it
    /// ("Raclettegewürzbutter", "Spekulatius-Gewürzkekse") the dish stays too.
    /// </summary>
    [GeneratedRegex(
        $@"(?<!\p{{L}})(?:(?:k(?:ä|ae)se-?)?(?:fondue|raclette)|{Chinoise}|{Bourguignonne}|(?<biscuit>spekulatius))-?gew(?:ü|ue)rz(?:e|salz|mischung(?:en)?|zubereitung(?:en)?)?{FoodEnds}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpiceMix();

    public static string Respell(string text) =>
        Meal().Replace(WithoutDishes(text), m => m switch
        {
            _ when m.Groups["what"].Success => m.Groups["what"].Value,
            _ when m.Groups["broth"].Success => InBroth,
            _ when m.Groups["oil"].Success => InOil,
            _ when m.Groups["animal"].Success => $"{MeatOf(m.Groups["animal"].Value)} {OfMeat}",
            _ => OfMeat,
        });

    /// <summary>The name as the histamine list knows it: rated as the meat or the broth, not as cheese.</summary>
    public static string AsListed(string name) =>
        Meal().Replace(WithoutDishes(name), m => m switch
        {
            _ when m.Groups["what"].Success => m.Groups["what"].Value,
            _ when m.Groups["animal"].Success => MeatOf(m.Groups["animal"].Value),
            _ when m.Value.StartsWith("br", StringComparison.OrdinalIgnoreCase) => "brühe",
            _ => "fleisch",
        });

    /// <summary>The text without the dish a food is bought for, and with one name for each kind of spice mix.</summary>
    private static string WithoutDishes(string text) =>
        SpiceMix().Replace(Purpose().Replace(text, string.Empty), m => m.Groups["biscuit"].Success ? BiscuitSpice : CheeseSpice);

    private static string MeatOf(string animal) =>
        animal.EndsWith("fleisch", StringComparison.OrdinalIgnoreCase) ? animal : animal + "fleisch";
}
