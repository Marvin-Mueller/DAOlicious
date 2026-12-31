using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "zum Beispiel", "zur Not" and "zum Teil" start like a purpose ("zum Braten"), but the food behind them may be the
/// one that goes in: "Öl, zum Beispiel Erdnussöl", "Öl, zur Not Butter", "Mehl, zum Teil Roggenmehl".
/// </summary>
internal static partial class ExamplePhrases
{
    /// <summary>The text with the words a choice is known by: "z. B." and "oder".</summary>
    public static string Respell(string text) =>
        OtherPick().Replace(Example().Replace(text, "z. B."), "oder");

    [GeneratedRegex(@"(?<![\p{L}-])zum\s+(?:beispiel|bsp\.?)(?![\p{L}-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Example();

    [GeneratedRegex(
        @"(?<![\p{L}-])(?:zur\s+(?:not|h(?:ä|ae)lfte)|zum\s+(?:(?:gro(?:ß|ss)en|gr(?:ö|oe)(?:ß|ss)ten|kleinen)\s+)?(?:gro(?:ß|ss))?teil)(?![\p{L}-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherPick();
}
