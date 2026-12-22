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
    private const string Gap = @"(?:-|(?<!mandeln)\x20)?";

    /// <summary>
    /// Before a piece also with spaces around the hyphen ("Mandel - Blättchen"). "Muskatnuss - Mehl"
    /// can be two foods, so ground nuts do not get this.
    /// </summary>
    private const string PieceGap = @"(?:\x20*-\x20*|(?<!mandeln)\x20+)?";

    private const string Half = "h(?:ä|ae)lften?";

    private const string Cut =
        $"kern(?:e|en)?|st(?:ü|ue)ck(?:e|en|chen|li)?|(?:bl|pl)(?:ä|ae)ttchen|bl(?:ä|ae)tter|stift(?:e|en|chen|li)?|splittern?|scheiben?|flocken|bruch|{Half}";

    private const string WordEnd = @"(?!\p{L}|-)";

    private const string DescribesGround =
        "natur|nature|bio|extra|fein|grob|gemahlen|geröstet|blanchiert|entölt|geschält|ungeschält|gesalzen|ungesalzen|weiss|weiß|roh|gehackt|hell|dunkel";

    /// <summary>The grade of a wheat flour ("405", ", Type 405", "(T 55)"), but not an amount ("100 g", "100 %").</summary>
    private const string WheatGrade =
        @"[\x20,(]+(?:(?:type?|t)\.?\x20*\d{2,4}|\d{3,4})\b(?!(?:[.,]\d+)?\x20*(?:%|(?:g|gr|gramm|ml|prozent)\b))";

    /// <summary>
    /// After a ground nut only words that add no food. In "Mandelgriess Pudding" the last word is the
    /// food and the wheat of "griess" has to stay, so any other word keeps the name as it is, also behind
    /// a describing one ("Mandelgriess fein Pudding"). So does the grade of a wheat flour ("Nussmehl 405").
    /// </summary>
    private const string NoOtherFood =
        $@"(?!(?:\x20+(?:{DescribesGround})\b)*(?:\x20+(?!(?:{DescribesGround}|und|oder|mit|ohne|für|zum|zur|aus|nach)\b)\p{{L}}|{WheatGrade}))";

    /// <summary>"Mandel Griess für Pudding" written apart can be almonds and semolina.</summary>
    private const string NoSemolinaForADish = @"(?!(?<=\x20)grie(?:ß|ss)\x20+(?:für|zum|zur)\b)";

    /// <summary>
    /// Right before "mehl": no space after a word that only ends in "nuss". Nobody sells nutmeg or
    /// veal as flour, so "Muskatnuss Mehl" and "Kalbsnuss Mehl" are two foods with a missing comma.
    /// "Pistazien Mehl" can be two foods as well, because it names the nuts in the plural.
    /// </summary>
    private const string RealNut =
        @"(?<!(?<=[\p{L}-])(?<!(?:hasel|wal|baum|erd|para|pekan|pecan|cashew|macadamia|kokos|tiger)-?)nu(?:ss|ß)n?\x20)(?<!pistazien\x20)";

    [GeneratedRegex(
        $@"(?<nut>nuss|nuß|mandel|cashew|pistazie|pekan|pecan|macadamia)n?(?:{Gap}(?:kern{Gap})?{RealNut}{NoSemolinaForADish}(?<ground>mehl|grie(?:ß|ss)|schrot){WordEnd}{NoOtherFood}|{PieceGap}(?:kern{PieceGap})?(?:(?<half>{Half})|{Cut})(?:{WordEnd}|(?=-(?:mix|mischung)(?!\p{{L}}))))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    /// <summary>Nuts whose flour has its own entry in traits.json, with swaps for ground nuts only.</summary>
    [GeneratedRegex(@"(?:(?<!erd)mandel|haselnuss|haselnuß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasFlourEntry();

    /// <summary>Halves of a walnut are often counted, so they keep an entry with half the weight.</summary>
    [GeneratedRegex(@"(?:wal|baum)nu(?:ss|ß)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HasHalfEntry();

    /// <summary>
    /// Behind a hyphen that is followed by a space any words join ("Hart- und/oder", "Ruch- resp.",
    /// "Ruch- wie auch"): the hyphen already says that the word before it lacks its end. Atomic, because
    /// "- und " fits both ways, so a long row of them would take exponential time.
    /// </summary>
    private const string Joining =
        @"(?>-(?:\x20*(?:und|u\.|oder|bzw\.?|sowie|[,/&+])\x20*|\x20+\p{L}+\.?(?:(?:\x20*/\x20*|\x20+)\p{L}+\.?){0,3}\x20+))";

    /// <summary>"Ruch- und", also at the start of a longer list ("Ruch-, Hasel- und").</summary>
    private const string SharesTheFlour =
        $@"(?<!(?:{NutBeforeNuss}|kokos|nuss|nuß)){Joining}(?:\p{{L}}+{Joining})*";

    /// <summary>
    /// What stands before a ground nut whose "mehl" is still wheat: a grain ("Vollkorn-Nussmehl",
    /// "Dinkel Haselnussmehl"), or a nut that is none, written apart ("Muskat Nuss Mehl").
    /// Joined to a bare "nuss", every word counts that is neither a nut nor describes one
    /// ("Muskatnuss-Mehl", "Vollwert-Nussmehl"): a wrong wheat warning is the safe side. The same goes
    /// for a word that shares the "mehl" with the nut ("Ruch- und Pistazienmehl"), unless it is a nut too.
    /// </summary>
    [GeneratedRegex(
        $@"(?<={SharesTheFlour}(?:\p{{L}}+e[mnrs]?\x20+)*\p{{L}}*-?|(?:korn|\bruch|graham|vollwert|\b(?:halb)?wei(?:ss|ß)|dinkel|(?<!buch)weizen|roggen|gersten?|hafer|emmer|kamut)(?:[\x20-]+\p{{L}}+e[mnrs]?)*[\x20-]*\p{{L}}*-?|\b(?:muskat|butter|kalbs?|rinds?|schweins?|lamms?|hirsch|reh)[\x20-]+(?=nu(?:ss|ß))|\p{{L}}-?(?<!(?:{NutBeforeNuss}|kokos|tiger|nuss|nuß)-?)(?<!\b(?:{DescribingWord})-?)(?=nu(?:ss|ß)))\G",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WheatInFront();

    /// <summary>The text with every shape of a nut read as the entry traits.json has for it.</summary>
    public static string Respell(string text) => Shape().Replace(text, m =>
    {
        var upToNut = text[..(m.Groups["nut"].Index + m.Groups["nut"].Length)];
        var nut = m.Groups["nut"].Value;
        return (m.Groups["ground"].Success, m.Groups["half"].Success) switch
        {
            (true, _) when KeepsItsWheat(text, m.Index) => m.Value,
            (true, _) when HasFlourEntry().IsMatch(upToNut) => nut + "mehl",
            (_, true) when HasHalfEntry().IsMatch(upToNut) => nut + "hälfte",
            _ => nut,
        };
    });

    /// <summary>A bare "nuss" starts the match itself, "hasel" and the like stand before it.</summary>
    private static bool KeepsItsWheat(string text, int nutStart) => WheatInFront().IsMatch(text, nutStart);

    private const string Excluded = @"(?:(?!\bmit\b)[^,()])*";

    /// <summary>
    /// Only words that describe the nuts ("ohne gehackte Mandeln", "ohne die Nüsse"). Each word is atomic:
    /// "gesalzenen" can be split in two ways, so a long row of such words would take exponential time.
    /// </summary>
    private const string BetweenOhneAndNut =
        @"(?>(?:(?:(?:un|fein|grob|zu|hinzu|bei)?ge\p{L}+(?:t|en)|enthalten|ander|\p{L}+iert|\p{L}+(?:ig|lich|isch)|ganz|halb|fein|grob|hell|trocken|dies|jed|irgendwelch|solch|ein|roh|gross|groß|klein|süss|süß|bitter)e?[nrs]?|die|alle|viele|weitere|extra)\s)*";

    /// <summary>
    /// "Nüsse ohne Mandelkerne" leaves the nuts out. They have to follow "ohne" directly:
    /// "Eis ohne Milch Walnuss" and "Brot ohne Zucker mit Walnuss" contain them.
    /// </summary>
    [GeneratedRegex(
        $@"\sohne\s{BetweenOhneAndNut}(?:(?:{DescribingWord}|{NutBeforeNuss})-)*\p{{L}}*(?:nuss|nuß|nüss|nuess|mandel|cashew|pistazie|pekan|pecan|macadamia){Excluded}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeavesOutNuts();

    /// <summary>
    /// A nut at the end of an exclusion that is about another food. A list ("ohne Hefe und Nüsse") and
    /// "ohne Zusatz von Nüssen" leave the nut out too, and so does an aside.
    /// </summary>
    [GeneratedRegex(
        @"^(?<food>.*\S)\s+ohne\s(?:(?!\b(?:mit|und|oder|sowie|noch|bzw|von|zum|zur|statt|anstatt|anstelle)\b)[^,()&+/;])*?(?:(?<=\sohne\s+\S.*\s)|(?<=\sohne\s\S*-))(?<nut>[\p{L}-]*(?:n[uü](?:ss|ß)|nuess|mandel|cashew|pistazie|pekan|pecan|macadamia)(?:e?[ns]|e)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NutBehindExcluded();

    /// <summary>
    /// The food and the nut an "ohne" between them is not about ("eis ohne milch walnuss" → "eis",
    /// "walnuss"), or null. A missing comma must not hide a nut that is in the food.
    /// </summary>
    public static (string Food, string Nut)? NutThatStays(string name) =>
        !LeavesOutNuts().IsMatch(name) && NutBehindExcluded().Match(RatedName(name) ?? name) is { Success: true } stays
        && !(IsBareNut(stays.Groups["nut"].Value) && PlainMeat().IsMatch(stays.Groups["food"].Value))
            ? (stays.Groups["food"].Value, name[stays.Groups["nut"].Index..])
            : null;

    /// <summary>Behind meat "Nuss" is a cut ("Kalbfleisch ohne Knochen Nuss"); a sausage can have nuts in it.</summary>
    [GeneratedRegex(
        @"(?:fleisch|\b(?:kalb|rind|schwein|lamm|hirsch|reh)(?!\p{L}*(?:wurst|würst|pastete|terrine|salami))\p{L}*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainMeat();

    [GeneratedRegex(@"\x20+(?:für|zum|zur)\x20", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Purpose();

    [GeneratedRegex(
        @"(?:nuss|nuß|nüsse|nuesse|mandeln?|cashews?|pistazien?|pekan|pecan|macadamias?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndsInNut();

    /// <summary>
    /// The nut in front of what it is bought for ("walnussstücke für guetzli" → "walnussstücke"), or null. The
    /// last word is a dish and must not be rated instead.
    /// </summary>
    public static string? NutBeforePurpose(string name)
    {
        var purpose = Purpose().Match(name);
        if (!purpose.Success)
        {
            return null;
        }

        var bought = name[..purpose.Index];
        return RatedName(bought) is not null || EndsInNut().IsMatch(bought) ? bought : null;
    }

    /// <summary>
    /// The nut without its shape ("gehackte haselnusskerne" → "gehackte haselnuss"), since the
    /// histamine list rates the nut and not its cut. null when the name does not end in a shape.
    /// "Mandel - Mehl" is rated as almonds, although its wheat stays (<see cref="PieceGap"/>).
    /// </summary>
    public static string? RatedName(string name)
    {
        var kind = SighiProfileRepository.WithoutTrailingKind(SpacedGround().Replace(TraitMatcher.WithPlainHyphens(name).TrimEnd(WordBreaks), "-"));
        var last = Shape().Matches(kind).LastOrDefault(m => m.Index + m.Length == kind.Length);
        return last is null ? null : kind[..(last.Groups["nut"].Index + last.Groups["nut"].Length)];
    }

    [GeneratedRegex(
        @"(?<=(?:nuss|nuß|mandel|cashew|pistazie|pekan|pecan|macadamia)n?)\x20*-\x20*(?=mehl|grie(?:ß|ss)|schrot)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpacedGround();

    private const string With = " mit ";

    /// <summary>
    /// The food a rated name puts before "mit" and its nuts ("mortadella mit pistazie" → "mortadella"), or null.
    /// </summary>
    public static string? FoodBeforeWith(string ratedName)
    {
        var with = ratedName.IndexOf(With, StringComparison.OrdinalIgnoreCase);
        return with > 0 ? ratedName[..with] : null;
    }

    /// <summary>The word a hyphen joins to the nut ("mortadella-pistazie" → "mortadella"), unless it describes the nut.</summary>
    public static string? WordBeforeHyphen(string ratedName)
    {
        var word = ratedName[(ratedName.LastIndexOf(' ', StringComparison.Ordinal) + 1)..];
        var hyphen = word.LastIndexOf('-', StringComparison.Ordinal);
        return hyphen <= 0 || DescribesTheNut(word[..hyphen], ratedName) ? null : word[..hyphen];
    }

    /// <summary>
    /// The separate words before the nut ("mortadella pistazie" → "mortadella") and after "mit", without
    /// those that describe it.
    /// </summary>
    public static IEnumerable<string> WordsBefore(string ratedName)
    {
        var with = ratedName.IndexOf(With, StringComparison.OrdinalIgnoreCase);
        var words = with > 0 ? ratedName[(with + With.Length)..] : ratedName;
        return words.Split(' ', StringSplitOptions.RemoveEmptyEntries)[..^1]
            .Select(w => w.Trim('-'))
            .Where(w => w.Any(char.IsLetter) && !DescribesTheNut(w, ratedName));
    }

    /// <summary>
    /// The nut of a rated name by itself, for a name that is not known as a whole ("salami mit
    /// mandel" → "mandel"), or null. A bare "nuss" counts only behind "mit": in "butter-nuss" the
    /// word before it says which nut it is, or that it is none.
    /// </summary>
    public static string? NutItself(string ratedName)
    {
        var with = ratedName.IndexOf(With, StringComparison.OrdinalIgnoreCase);
        var nut = LastWord(ratedName);
        var behindWith = with > 0 ? ratedName[(with + With.Length)..] : null;
        return IsBareNut(nut) ? behindWith : nut;
    }

    /// <summary>
    /// A nut shape and the food behind it ("walnusskern-nudeln" → "walnuss", "nudeln"), or null.
    /// </summary>
    public static (string Nut, string Food)? BeforeFood(string name)
    {
        var text = TraitMatcher.WithPlainHyphens(name);
        var end = text.LastIndexOfAny(WordBreaks);
        return end > 0 && RatedName(text[..end].TrimEnd(WordBreaks)) is { } nut ? (nut, text[(end + 1)..]) : null;
    }

    private static readonly char[] WordBreaks = [' ', '-'];

    private static string LastWord(string name) => name[(name.LastIndexOfAny(WordBreaks) + 1)..];

    private static bool IsBareNut(string word) =>
        word.Equals("nuss", StringComparison.OrdinalIgnoreCase) || word.Equals("nuß", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The name of a nut only describes a bare "nuss" ("Cashew-Nusskerne"). Before a nut with a name
    /// of its own it is a second nut ("Cashew-Pistazienkerne").
    /// </summary>
    private static bool DescribesTheNut(string word, string ratedName) =>
        Describing().IsMatch(word) || (IsBareNut(LastWord(ratedName)) && KindOfNut().IsMatch(word));

    private const string NutBeforeNuss = "hasel|wal|baum|erd|para|pekan|pecan|macadamia|cashew|pistazien?|mandel";

    private const string DescribingWord =
        "bio|demeter|fairtrade|tk|tiefkühl|natur|roh|back|gourmet|röst|edel|premium|deko|snack|knabber|süss|süß|bitter";

    [GeneratedRegex(
        $@"^(?:(?:{DescribingWord})(?:-|$))+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Describing();

    [GeneratedRegex(
        $@"^(?:(?:{DescribingWord}|{NutBeforeNuss})(?:-|$))+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KindOfNut();
}
