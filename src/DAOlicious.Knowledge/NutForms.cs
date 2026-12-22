using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for the shapes a nut is sold in. Kernels, pieces, slivers and flakes are the nut
/// itself, but German writes them as compounds whose last part is no food of its own
/// ("Haselnuss|kerne", "Mandel|blättchen"), so without this they miss the nut's swaps and its
/// place on the histamine list. Ground nuts ("Pistazien|mehl", "Mandel|griess") would even take
/// the wheat of the last part. One rule instead of an entry per nut and shape.
///
/// The name has to end after the shape: "Mandelsplitterschokolade" and "Mandelblättchen-Kruste"
/// are foods of their own. Only a mix of pieces ("Walnusskern-Mischung") is still the
/// nut; written as one word it would end in "nussmischung", the entry for mixed nuts.
/// </summary>
internal static partial class NutForms
{
    /// <summary>
    /// Written as one word, with a hyphen or apart ("Walnuss Kerne"). Not after "Mandeln ": next to
    /// a plural, "Mehl" is a food of its own and its wheat has to stay.
    /// </summary>
    private const string Gap = @"(?:[-\u2010\u2011]|(?<!mandeln)\x20)?";
    private const string Half = "h(?:ä|ae)lften?";

    private const string Cut =
        $"kern(?:e|en)?|st(?:ü|ue)ck(?:e|en|chen|li)?|(?:bl|pl)(?:ä|ae)ttchen|bl(?:ä|ae)tter|stift(?:e|en|chen|li)?|splittern?|scheiben?|flocken|bruch|{Half}";

    private const string WordEnd = @"(?!\p{L}|[-\u2010\u2011])";

    /// <summary>
    /// After a ground nut only words that add no food. In "Mandelgriess Pudding" the last word is the
    /// food and the wheat of "griess" has to stay, so any other word keeps the name as it is.
    /// </summary>
    private const string NoOtherFood =
        @"(?!\x20+(?!(?:und|oder|mit|ohne|für|zum|zur|aus|nach|natur|nature|bio|extra|fein|grob|gemahlen|geröstet|blanchiert|entölt|geschält|ungeschält|gesalzen|ungesalzen|weiss|weiß|roh|gehackt|hell|dunkel)\b)\p{L})";

    /// <summary>
    /// "Muskatnuss Mehl" and "Kalbsnuss Mehl" are two foods with a missing comma: nobody sells nutmeg
    /// or veal as flour, so after a space only a real nut takes the wheat of "mehl" away.
    /// </summary>
    private const string RealNut =
        @"(?<!(?<=[\p{L}-])(?<!(?:hasel|wal|baum|erd|para|pekan|pecan|cashew|macadamia|kokos|tiger)-?)nu(?:ss|ß)n?\x20)";

    [GeneratedRegex(
        $@"(?<nut>nuss|nuß|mandel|cashew|pistazie|pekan|pecan|macadamia)n?{Gap}(?:kern{Gap})?(?:{RealNut}(?<ground>mehl|grie(?:ß|ss)|schrot){WordEnd}{NoOtherFood}|(?:(?<half>{Half})|{Cut})(?:{WordEnd}|(?=[-\u2010\u2011](?:mix|mischung)(?!\p{{L}}))))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    /// <summary>Nuts whose flour has its own entry in traits.json, with swaps for ground nuts only.</summary>
    [GeneratedRegex(@"(?:(?<!erd)mandel|haselnuss|haselnuß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasFlourEntry();

    /// <summary>Halves of a walnut are often counted, so they keep an entry with half the weight.</summary>
    [GeneratedRegex(@"(?:wal|baum)nu(?:ss|ß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasHalfEntry();

    /// <summary>The text with every shape of a nut read as the entry traits.json has for it.</summary>
    public static string Respell(string text) => Shape().Replace(text, m =>
    {
        var upToNut = text[..(m.Groups["nut"].Index + m.Groups["nut"].Length)];
        var nut = m.Groups["nut"].Value;
        return (m.Groups["ground"].Success, m.Groups["half"].Success) switch
        {
            (true, _) when HasFlourEntry().IsMatch(upToNut) => nut + "mehl",
            (_, true) when HasHalfEntry().IsMatch(upToNut) => nut + "hälfte",
            _ => nut,
        };
    });

    private const string Excluded = @"(?:(?!\bmit\b)[^,()])*";

    /// <summary>
    /// "Nüsse ohne Mandelkerne": the food in front of the nuts it does not contain. What follows
    /// "mit", a comma or a bracket is in the food again ("Brot ohne Zucker mit Walnuss").
    /// </summary>
    [GeneratedRegex(
        $@"^(?<food>.*\S)\s+ohne\s{Excluded}(?:nuss|nuß|nüss|nuess|mandel|cashew|pistazie|pekan|pecan|macadamia){Excluded}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeavesOutNuts();

    /// <summary>
    /// The name the histamine list should rate instead: the nut without its shape ("gehackte
    /// haselnusskerne" → "gehackte haselnuss"), since the list rates the nut and not its cut, or the
    /// food in front of excluded nuts ("nüsse ohne mandelkerne" → "nüsse"). null when neither applies.
    /// </summary>
    public static string? RatedName(string name)
    {
        if (LeavesOutNuts().Match(name) is { Success: true } without)
        {
            return RatedName(without.Groups["food"].Value) ?? without.Groups["food"].Value;
        }

        var kind = SighiProfileRepository.WithoutTrailingKind(name);
        var last = Shape().Matches(kind).LastOrDefault(m => m.Index + m.Length == kind.Length);
        return last is null ? null : kind[..(last.Groups["nut"].Index + last.Groups["nut"].Length)];
    }

    /// <summary>
    /// The food a rated name puts before its nuts ("mortadella mit pistazie", "mortadella-pistazie"
    /// → "mortadella"), whose own rating counts too. null when the nut stands alone or only a word
    /// that describes it comes first ("bio-haselnuss", "para-nuss").
    /// </summary>
    public static string? FoodInFront(string ratedName)
    {
        var with = ratedName.IndexOf(" mit ", StringComparison.OrdinalIgnoreCase);
        if (with > 0)
        {
            return ratedName[..with];
        }

        var word = ratedName[(ratedName.LastIndexOf(' ', StringComparison.Ordinal) + 1)..];
        var hyphen = word.LastIndexOfAny(['-', '\u2010', '\u2011']);
        return hyphen <= 0 || DescribesTheNut().IsMatch(word[..hyphen]) ? null : word[..hyphen];
    }

    [GeneratedRegex(
        @"^(?:(?:bio|demeter|natur|roh|röst|edel|premium|deko|snack|knabber|süss|süß|bitter|hasel|wal|baum|erd|para|pekan|pecan|macadamia|cashew|pistazien?|mandel)(?:[-\u2010\u2011]|$))+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DescribesTheNut();
}
