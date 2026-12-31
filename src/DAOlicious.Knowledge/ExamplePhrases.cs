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
    /// ("Nudeln, zur Not ohne Ei"), so it is dropped, up to a word that adds a food ("z. B. ohne Zucker inkl. Nüsse").
    /// </summary>
    public static string Respell(string text)
    {
        var plain = OtherPick().Replace(Example().Replace(text, "z. B."), OtherPickMark);
        plain = PickWithout().Replace(plain, string.Empty);
        return BehindWithout().Replace(plain, ", ").Replace(OtherPickMark, "oder", StringComparison.Ordinal);
    }

    /// <summary>Keeps the respelled words apart from an "oder" that joins two foods of a list.</summary>
    private const string OtherPickMark = "\u0001";

    private const string Pick = @"(?:(?<![\p{L}.])z\.?\s?b\.|\u0001)";

    /// <summary>One word of a state. Atomic, so that a long row of them is read once.</summary>
    private const string StateWord =
        @"(?>(?:ge(?!\p{L}*(?:brot|gericht)(?!\p{L}))\p{L}+t|\p{L}+iert|(?:auf|an|ab|ein|vor)ge\p{L}+t"
        + "|(?:auf|an|ab|vor|ein)?ge(?:schmolzen|schnitten|rieben|braten|backen|froren|hoben)"
        + "|entkernt|entsteint|verquirlt|zerdrückt|zerlassen|aufgelöst|weich|flüssig|kalt|warm|roh|ganz|halb|fein|grob|frisch"
        + @"|sehr|kurz|leicht|klein|dünn|dick|nur|schon|bereits|noch|und|oder)(?!\p{L}))";

    /// <summary>
    /// "Butter, zur Hälfte für den Fisch", "Butter, zum Teil geschmolzen, laktosefrei": said of the food in front, no
    /// other pick.
    /// </summary>
    private const string NoPick =
        @"\s*:?\s*(?:(?:f(?:ü|ue)rs?|zu[mr])(?!\p{L})|" + StateWord + @"(?:\s+" + StateWord + @")*\s*(?:$|[,;:()]))";

    [GeneratedRegex(@"[\s,]*" + Pick + @"\s*:?\s*(?:auch\s+|ganz\s+)?ohne\s(?:(?!\s(?:und\s+)?(?:(?:mit|aus|in|im)(?!\p{L})|(?!" + AddingWords.OnNoFood + ")" + AddingWords.Pattern + @"))[^,;()+&\d])*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PickWithout();

    [GeneratedRegex(@"(?<=(?<!\p{L})ohne\s[^,;()]{1,60})\s+(?=" + Pick + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BehindWithout();

    [GeneratedRegex(@"(?<![\p{L}-])zum\s+(?:beispiel|bsp\.?)(?![\p{L}-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Example();

    [GeneratedRegex(
        @"(?<![\p{L}-])(?:zur\s+(?:not|h(?:ä|ae)lfte)|zum\s+(?:(?:gro(?:ß|ss)en|gr(?:ö|oe)(?:ß|ss)ten|kleinen)\s+)?(?:gro(?:ß|ss))?teil)(?![\p{L}-])(?!" + NoPick + ")",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherPick();
}
