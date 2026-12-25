using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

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
        + "|dosen?|bu(?:e)?chsen?|glas|glaser|becher|tassen?|packchen|pck|pkg|packung|beutel|scheiben?|handvoll|spritzer|schuss|tropfen|knollen?)";

    /// <summary>A new part behind the food with up to two words of degree, but not "in dicke Scheiben".</summary>
    private const string PartStart = @"(?:^[a-z-]+\s+|[,;(]\s*|\s[-–—]\s+)(?:(?!(?:in|fur|nicht|mittler[a-z]*)\b)[a-z]+\.?\s+){0,2}";

    private const string PartEnd = @"\s*(?:[,;)]|$)";

    /// <summary>"gehäuft", "gehäufter TL", "groß geraten": what may follow a size or degree before its part ends.</summary>
    private const string SizeTail = $@"(?:\s+{Unit}\.?)?(?:\s+(?:(?:ab|be)?gemessen|bemessen|geraten|gewahlt|gefullt))?";

    /// <summary>A number of these is a time, a length or a degree and no amount of food.</summary>
    private const string NoAmount = @"(?:(?:cm|mm|sek|sekunden?|min|minuten?|std|stunden?|tage?n?|wochen?|monate?n?|grad|mal|x)\b|[°%])";

    /// <summary>One of <see cref="Number"/> or a small number as a word.</summary>
    private const string Count = $"(?:{Number}|(?:eine?[nrm]?|zwei|drei|vier|funf|sechs|acht)\\b)";

    /// <summary>A measure or piece above the usual one, or at least the usual one, with its ending.</summary>
    private const string Size = "(?:gross(?:er)?|dick|riesig|gehauft|voll|kraftig|uppig)(?:e[nrsm]?)?";

    /// <summary>What says of any amount that it is only the least, also of a weight.</summary>
    private const string AtLeast = "(?:gut|(?:reichlich|ordentlich|grosszugig)(?:e[nrsm]?)?|mind(?:\\.|estens)?|min\\.)";

    /// <summary>Whether the amount of <paramref name="canonicalName"/> in the line is only a part or the least of it.</summary>
    /// <param name="canonicalName">The food the ingest read in the line.</param>
    /// <param name="rawText">The line as written.</param>
    /// <param name="content">What a unit of the food weighs, to compare a weight in brackets with.</param>
    public static bool IsOpen(string canonicalName, string rawText, DoseContent? content = null)
    {
        var line = Plain(rawText);
        var food = line.IndexOf(FirstWord().Match(Plain(canonicalName)).Value, StringComparison.Ordinal);
        // A food the line spells another way: judge all of it as the amount, rather too strict than too mild.
        var (amount, rest) = food < 0 ? (line, line) : (line[..food], line[food..]);
        var plain = SameAgain().Replace(amount, " ");
        var weighed = Weighed().Match(plain);
        return Range().IsMatch(amount)
            // The size of a weighed food changes nothing: "100 g große Aprikosen".
            || Enlarged().IsMatch(weighed.Success ? weighed.Value : plain)
            || AtLeastBehind().IsMatch(rest)
            || (!weighed.Success && (SizeBehind().IsMatch(rest) || WeighsMoreInBrackets(line, amount, content)))
            || (Each().IsMatch(amount) && SeveralPurposes().IsMatch(rest))
            || NamesMoreInFront(plain)
            || NamesMore(SameAgain().Replace(rest, " "));
    }

    private static bool NamesMore(string text) => MoreNumbers().IsMatch(text) || More().IsMatch(Cut().Replace(text, " "));

    /// <summary>"1 TL (+ 1 TL) Honig", "1 TL und 1 Prise Honig": in front of the food only what follows the first amount counts.</summary>
    private static bool NamesMoreInFront(string amount) =>
        AddedInFront().IsMatch(amount) || Bracket().Matches(amount).Any(b => NamesMore(b.Value));

    /// <summary>
    /// "1 Zehe Knoblauch (ca. 10 g)": the ingest counts the clove with its usual weight, so a heavier one leaves
    /// the amount open. Without a usual weight the dose is unknown anyway.
    /// </summary>
    private static bool WeighsMoreInBrackets(string line, string amount, DoseContent? content)
    {
        if (content is null || Measure().Match(amount) is not { Success: true } measure)
        {
            return false;
        }

        var count = Value(measure.Groups["number"].Value);
        var usual = count * content.GramsPerUnit.GetValueOrDefault(UnitKey(measure.Groups["unit"].Value));
        return usual > 0 && SameAgain().Matches(line).Any(m => (m.Groups["each"].Success ? count : 1) * Grams(m, content) > usual * Rounding);
    }

    /// <summary>A spoon of 15 ml honey is 21.3 g, the table says 21.</summary>
    private const decimal Rounding = 1.05m;

    private static decimal? Grams(Match written, DoseContent content) =>
        Value(written.Groups["number"].Value) * written.Groups["unit"].Value switch
        {
            "g" or "gr" or "gramm" => 1m,
            "kg" => 1000m,
            "mg" => 0.001m,
            "ml" => PerMillilitre(content),
            "cl" => 10 * PerMillilitre(content),
            "dl" => 100 * PerMillilitre(content),
            "l" or "liter" => 1000 * PerMillilitre(content),
            var unit => content.GramsPerUnit.TryGetValue(UnitKey(unit), out var grams) ? grams : null,
        };

    private static decimal PerMillilitre(DoseContent content) => content.GramsPerUnit.GetValueOrDefault("ml", 1m);

    private static string UnitKey(string unit) => unit switch
    {
        "essloffel" or "essl" => "el",
        "teeloffel" or "teel" or "kl" => "tl",
        "zehen" => "zehe",
        "prisen" => "prise",
        "messerspitze" or "messerspitzen" => "msp",
        "stuck" or "stucke" or "stk" or "st" => string.Empty,
        _ => unit,
    };

    /// <summary>"1 ½", "1/2", "3,5"; an unreadable number is 0, so it is never compared.</summary>
    private static decimal Value(string number) => number
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Sum(part => part.Split('/', '⁄') is [var top, var bottom] && Parsed(bottom) > 0
            ? Parsed(top) / Parsed(bottom)
            : Parsed(part));

    private static decimal Parsed(string number)
    {
        var whole = number.TrimEnd('½', '¼', '¾', '⅓', '⅔', '⅛', '⅜', '⅝', '⅞');
        var fraction = whole.Length < number.Length ? (decimal)CharUnicodeInfo.GetNumericValue(number[^1]) : 0;
        return fraction + (decimal.TryParse(whole.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : 0);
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

        // "gehaeuft" is "gehäuft"; both sides of every comparison are folded the same way.
        return builder.Replace("ae", "a").Replace("oe", "o").Replace("ue", "u").ToString();
    }

    [GeneratedRegex(@"^[a-z]*")]
    private static partial Regex FirstWord();

    /// <summary>"1-2", "1 – 2", "1 bis 2", "eine oder zwei".</summary>
    [GeneratedRegex($@"{Count}\s*(?:[-–—]|bis|oder)\s*{Count}")]
    private static partial Regex Range();

    /// <summary>"gut 100 g": the text up to a weight in front of the food.</summary>
    [GeneratedRegex($@"^.*?{Number}\s*{Weight}\b")]
    private static partial Regex Weighed();

    /// <summary>In front of the food, where "mittelgroß" and "m.-große" are the usual size and "guter Honig" is none.</summary>
    [GeneratedRegex($@"(?<![a-z]|m\.-)(?:{Size}|{AtLeast}|gute[a-z]*\s+{Unit}|uber|mehr)(?![a-z])")]
    private static partial Regex Enlarged();

    /// <summary>"Knoblauchzehe, groß", "TL Honig (gut gehäuft)", "Zehe Knoblauch, eher groß und gepresst": a size of the food itself.</summary>
    [GeneratedRegex($@"(?:{PartStart}|\b(?:und|sowie)\s+){Size}{SizeTail}(?:{PartEnd}|\s*[&/]|\s+(?:und|sowie|u\.|bis|oder)\s)")]
    private static partial Regex SizeBehind();

    [GeneratedRegex($@"{PartStart}{AtLeast}{SizeTail}{PartEnd}")]
    private static partial Regex AtLeastBehind();

    /// <summary>"1 TL Honig (ca. 7 g)": the same amount in another unit.</summary>
    [GeneratedRegex($@"\(\s*(?:(?:ca\.?|circa|etwa|rund|knapp|(?<each>a|je)|=)\s*)?(?<number>{Number})\s*(?<unit>{Unit})\.?\s*\)")]
    private static partial Regex SameAgain();

    /// <summary>
    /// More of a food behind the first one: "+ 1 TL", ", eine Prise Zwiebelpulver", "und 1 Zwiebel", "oder mehr",
    /// "pro Person". A number without a unit counts only where a new part starts, and not as a measure of the
    /// pieces: ", in 4 Spalten", ", 2 cm gross".
    /// </summary>
    [GeneratedRegex(
        $@"\+|\b(?:plus|mehr|nochmals?|zusatzlich|pro|je(?!\s+nach\b)|extra\s+(?:zum|fur))\b|\b(?:{Number}|eine?|eine[nr]|halbe[rn]?|zwei|drei)\s*{Unit}\b"
        + $@"|(?:[,;(&]|\b(?:und|sowie|oder)\b)\s*(?:etwas|wenig|{Number}\s*(?!{NoAmount})[a-z])")]
    private static partial Regex More();

    /// <summary>
    /// Another number without a unit: "(1-2)", "(2x)", "(oder 2)", ", ggf. auch 2", "(bis zu 2 kleine)", but not
    /// "(Type 550)" or ", bis zu 5 Tage haltbar". The number is atomic, or "15 Tage" would pass as "1".
    /// </summary>
    [GeneratedRegex(
        $@"[,;(]\s*(?:(?:{MaybeWord}|ca\.?|circa|etwa)\s*)*{Number}\s*(?:[-–—]|bis|oder)\s*{Number}{PartEnd}"
        + $@"|[,;(]\s*(?:{Count}\s*(?:x|mal)|zweimal|doppelte\s+menge){PartEnd}"
        + $@"|\b(?:{MaybeWord}|je\s+nach\s+[a-z]+)\s*(?:(?:ca\.?|circa|etwa)\s*)?"
        + $@"(?:{Count}{PartEnd}|(?>(?:{Number}|(?:zwei|drei|vier|funf|sechs|acht)\b)(?:\s*(?:[-–—]|bis|oder)\s*{Count})?)(?!\s*{NoAmount}))")]
    private static partial Regex MoreNumbers();

    private const string MaybeWord =
        @"(?:oder|bis(?:\s+zu)?|auch|gerne?|ruhig|besser|lieber|eventuell|vielleicht|knapp|maximal|(?:aller)?hochstens|zwischen)\b|(?:evtl|ggf|bzw|max)\b\.?";

    /// <summary>"in 4 Stücke geschnitten" is the cut of the one amount, "in 2 EL Öl" an amount of another food, "bis zu 2 TL" more of this one.</summary>
    [GeneratedRegex($@"\b(?:in|(?<!\bbis\s+)zu)\s+(?:(?:ca\.?|circa|etwa|je)\s+)?{Count}(?:\s*(?:[-–—]|bis|oder)\s*{Count})?\s*(?:[a-z]+\s+)?{Unit}\b")]
    private static partial Regex Cut();

    [GeneratedRegex(@"\([^()]*\)?")]
    private static partial Regex Bracket();

    /// <summary>"1 + 1 TL", "1 TL und 1 Prise"; "1 TL milder und flüssiger Honig" is one amount.</summary>
    [GeneratedRegex($@"\+|\b(?:plus|nochmals?|zusatzlich|pro)\b|\b(?:und|sowie)\s*(?:etwas|wenig|{Count})")]
    private static partial Regex AddedInFront();

    [GeneratedRegex(@"^\W*je\b")]
    private static partial Regex Each();

    /// <summary>"je 1 TL Honig für die Sauce und das Dressing", "für beide Saucen", "(Sauce und Dressing)".</summary>
    [GeneratedRegex($@"\([^()]*(?:\b(?:und|sowie)\b|[&+/,])|\b(?:fur|zu[mr]?|in|auf)\b(?:.*?(?:\b(?:und|sowie)\b|[&+/,])|\s+(?:{Count}|beide|alle|jede))")]
    private static partial Regex SeveralPurposes();

    /// <summary>The first number in front of the food with its unit, if any.</summary>
    [GeneratedRegex($@"(?<number>{Number}(?:\s+[½¼¾⅓⅔⅛⅜⅝⅞]|\s+\d/\d)?)\s*(?<unit>{Unit}?)\b")]
    private static partial Regex Measure();
}
