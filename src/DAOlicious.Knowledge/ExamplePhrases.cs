using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "zum Beispiel", "zur Not" and "zum Teil" start like a purpose ("zum Braten"), but the food behind them may be the
/// one that goes in: "Öl, zum Beispiel Erdnussöl", "Öl, zur Not Butter", "Mehl, zum Teil Roggenmehl".
/// </summary>
internal static partial class ExamplePhrases
{
    /// <summary>
    /// The text with the words a choice is known by: "z. B." and "oder". They end an "ohne" in front ("Müsli ohne
    /// Zucker z. B. Nussmüsli" has the nuts), and an "ohne" behind them is only said of the example or the other pick
    /// ("Nudeln, zur Not ohne Ei"), so it is dropped. A food added behind it ("z. B. ohne Haut
    /// in veganer Sauce") joins with "mit": so its "vegan" leaves the food in front alone, and an "ohne" in front does
    /// not run on into it.
    /// </summary>
    public static string Respell(string text)
    {
        var plain = OtherPick().Replace(Example().Replace(text, "z. B."), OtherPickMark);
        plain = PickWithout().Replace(plain, Joined);
        return Mark().Replace(BehindWithout().Replace(plain, ", "), mark => mark.Groups["open"].Success ? mark.Groups["open"].Value + "oder" : ", oder");
    }

    /// <summary>What stands in for the dropped "ohne …": in "Nudeln, z. B. ohne Ei, glutenfrei" the pasta may hold gluten.</summary>
    private static string Joined(Match dropped) => dropped switch
    {
        _ when dropped.Groups["adds"].Success => " mit ",
        _ when dropped.Groups["free"].Success => " z. B. ",
        _ => string.Empty,
    };

    /// <summary>Keeps the respelled words apart from an "oder" that joins two foods of a list.</summary>
    private const string OtherPickMark = "\u0001";

    /// <summary>
    /// The comma keeps the free-from word of the first food off the other pick: "Glutenfreies Mehl zur Hälfte
    /// Weizenmehl und 20 g Zucker".
    /// </summary>
    [GeneratedRegex("(?<open>^|[(])?[\\s,]*" + OtherPickMark)]
    private static partial Regex Mark();

    private const string Pick = @"(?:(?<![\p{L}.])z\.?\s?b\.|\u0001)";

    /// <summary>
    /// One word of a state. A list, because "ge…t" is a food as well ("Geflügelwurst", "Gerstenbrot"), and an unknown
    /// state only makes the line stricter. Atomic, so that a long row of them is read once.
    /// </summary>
    private const string StateWord =
        "(?>(?:(?:auf|an|ab|ein|vor)?ge(?:hackt|würfelt|raspelt|rührt|siebt|schält|kocht|röstet|viertelt|hobelt|presst|häutet|putzt|kühlt|toastet|zupft|tropft|stampft|dämpft|dünstet|grillt|taut|wärmt"
        + "|schmolzen|schnitten|rieben|braten|backen|froren|hoben|mahlen|waschen)"
        + @"|\p{L}+iert|entkernt|entsteint|verquirlt|zerdrückt|zerlassen|aufgelöst|weich|flüssig|kalt|warm|roh|ganz|halb|fein|grob|frisch"
        + @"|sehr|kurz|leicht|klein|dünn|dick|nur|schon|bereits|noch|und|oder)(?!\p{L}))";

    /// <summary>
    /// "Butter, zur Hälfte für den Fisch", "Butter, zum Teil geschmolzen, laktosefrei": said of the food in front, no
    /// other pick. And in "Vegane Sauce, zum Beispiel auf Thunfisch" the "auf" already adds the food.
    /// </summary>
    private const string NoPick =
        @"\s*:?\s*(?:(?:f(?:ü|ue)rs?|zu[mr])(?!\p{L})|(?:mit|aus|in|[ai]m|" + AddingWords.Pattern + @")(?!\p{L})|" + StateWord + @"(?:\s+" + StateWord + @")*\s*(?:$|[,;:()]))";

    /// <summary>The word, sign or amount another food starts with.</summary>
    private const string AddsFood =
        @"(?:\s+(?:und\s+)?(?:(?:mit|aus|in|im)(?!\p{L})|(?!" + AddingWords.OnNoFood + ")" + AddingWords.Pattern
        + @"):?(?=\s*[\p{L}\d])|\s*[&+;](?=\s*[\p{L}\d])|\s+(?=(?:etwas|(?:ein\s+)?wenig)\s)|\s*(?=\d))";

    /// <summary>
    /// What a free-from word of the example ends at. A state, a purpose or a food joined behind it leaves it with the
    /// example: in "Nudeln, z. B. ohne Salz, glutenfrei und Butter" the pasta may hold gluten. Right in front of a
    /// food it describes that one ("z. B. ohne Soja, laktosefreier Käse"), and in front of "oder" and "auf" the line
    /// reads right without this: there the word would make the next food an example of a vegan one in front.
    /// </summary>
    private const string AloneBehind =
        @"(?:\s+" + StateWord + @")*(?:\s*(?:$|[,;:()&+])|\s+(?:und|sowie|mit|zu[mr]?|(?!auf(?!\p{L}))" + AddingWords.Pattern + @")(?!\p{L}))";

    [GeneratedRegex(@"[\s,]*" + Pick + @"\s*:?\s*(?:auch\s+|ganz\s+)?ohne\s(?:(?!" + AddsFood + @")[^,;()+&\d])*(?:(?<adds>" + AddsFood + @")|(?<=z\.?\s?b\.[^,;()]*)(?<free>\s*,\s*)(?=(?:\p{L}*frei|vegan|vegetarisch|pflanzlich)(?:e[mnrs]?)?" + AloneBehind + "))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PickWithout();

    [GeneratedRegex(@"(?<=(?<!\p{L})ohne\s[^,;()]{1,60})\s+(?=" + Pick + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BehindWithout();

    [GeneratedRegex(@"(?<![\p{L}-])zum\s+(?:beispiel|bsp(?:\.|(?!\.)))(?![\p{L}-])(?!" + NoPick + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Example();

    [GeneratedRegex(
        @"(?<![\p{L}-])(?:zur\s+(?:not|h(?:ä|ae)lfte)|zum\s+(?:(?:gro(?:ß|ss)en|gr(?:ö|oe)(?:ß|ss)ten|kleinen)\s+)?(?:gro(?:ß|ss))?teil)(?![\p{L}-])(?!" + NoPick + ")",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherPick();
}
