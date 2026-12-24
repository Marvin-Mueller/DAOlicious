using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Whether a recipe line leaves open how much of its food it means. The ingest stores one number and one unit:
/// the lower end of "1-2 Prisen", a plain pinch for "1 große Prise", only the first of two amounts. A small
/// dose must not rest on such a number (ADR 0028: nothing turns small by guessing). Ingest only.
/// </summary>
internal static partial class WrittenAmount
{
    private const string Number = @"[\d½¼¾⅓⅔⅛⅜⅝⅞][\d.,/½¼¾⅓⅔⅛⅜⅝⅞]*";

    private const string Weight = "(?:g|gr|gramm|kg|mg|ml|cl|dl|l|liter)";

    private const string Unit =
        $"(?:{Weight}|el|tl|kl|essl|teel|(?:ess|tee|kaffee)?loffel|prisen?|msp|messerspitzen?|zehen?|stucke?|stk|st|bund"
        + "|dosen?|glas|glaser|becher|tassen?|packchen|pck|pkg|packung|beutel|scheiben?|handvoll|spritzer|schuss|tropfen)";

    /// <summary>Whether the amount of <paramref name="canonicalName"/> in the line is only a part or the least of it.</summary>
    public static bool IsOpen(string canonicalName, string rawText)
    {
        var line = Plain(rawText);
        var food = line.IndexOf(FirstWord().Match(Plain(canonicalName)).Value, StringComparison.Ordinal);
        // A food the line spells another way: judge all of it as the amount, rather too strict than too mild.
        var (amount, rest) = food < 0 ? (line, line) : (line[..food], line[food..]);
        var weighed = Weighed().Match(amount);
        return Range().IsMatch(amount)
            // The size of a weighed food changes nothing: "100 g große Aprikosen".
            || Enlarged().IsMatch(weighed.Success ? weighed.Value : amount)
            || (!weighed.Success && SizeBehind().IsMatch(rest))
            || More().IsMatch(SameAgain().Replace(rest, " "));
    }

    /// <summary>Lower case without accents, but with the punctuation that tells a range from two numbers.</summary>
    private static string Plain(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Replace("ß", "ss", StringComparison.Ordinal).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                _ = builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"^[a-z]*")]
    private static partial Regex FirstWord();

    /// <summary>"1-2", "1 – 2", "1 bis 2", "1 oder 2".</summary>
    [GeneratedRegex($@"{Number}\s*(?:[-–—]|bis|oder)\s*{Number}")]
    private static partial Regex Range();

    /// <summary>"gut 100 g": the text up to a weight in front of the food.</summary>
    [GeneratedRegex($@"^.*?{Number}\s*{Weight}\b")]
    private static partial Regex Weighed();

    /// <summary>A measure or piece above the usual one. "mittelgroß" and "m.-große" are the usual one.</summary>
    [GeneratedRegex(@"(?<![a-z]|m\.-)(?:gross|dick|riesig|gehauft|volle|gut|kraftig|reichlich|ordentlich|uppig|mind)")]
    private static partial Regex Enlarged();

    /// <summary>"Knoblauchzehe, groß", "Zehe Knoblauch (sehr groß)": the size and nothing else.</summary>
    [GeneratedRegex(@"[,(]\s*(?:sehr\s+)?(?:gross|dick|riesig)[a-z]*\s*(?:[,)]|$)")]
    private static partial Regex SizeBehind();

    /// <summary>"1 TL Honig (ca. 7 g)": the same amount in another unit.</summary>
    [GeneratedRegex($@"\(\s*(?:(?:ca\.?|circa|etwa|rund|a|=)\s*)?{Number}\s*{Unit}\.?\s*\)")]
    private static partial Regex SameAgain();

    /// <summary>
    /// More of a food behind the first one: "+ 1 TL", ", eine Prise Zwiebelpulver", "und 1 Zwiebel", "oder mehr",
    /// "pro Person". A number without a unit counts only where a new part starts, and not as a measure of the
    /// pieces: ", in 4 Spalten", ", 2 cm gross".
    /// </summary>
    [GeneratedRegex(
        $@"\+|\b(?:plus|mehr|nochmals?|zusatzlich|pro|je)\b|\b(?:{Number}|eine?|einen|halbe[rn]?|zwei|drei)\s*{Unit}\b"
        + $@"|(?:[,;(&]|\b(?:und|sowie|oder)\b)\s*(?:etwas|wenig|{Number}\s*(?!(?:cm|mm|min|minuten?|std|stunden?|mal|x)\b)[a-z])")]
    private static partial Regex More();
}
