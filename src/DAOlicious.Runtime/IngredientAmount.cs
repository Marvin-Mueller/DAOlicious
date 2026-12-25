using System.Globalization;

namespace DAOlicious.Data;

/// <summary>
/// An ingredient line cut into the amount it starts with and the rest ("300 g Rahm" →
/// "300 g" and "Rahm"), so lists can show the amounts in a column of their own (
/// docs/plans/calm-recipe-details.md). Presentation only: plain string reading of the line as
/// it is shown (already scaled), no knowledge base, no rating. A line that does not start
/// with a number, or whose amount would not fit a narrow column, stays whole.
/// </summary>
public static class IngredientAmount
{
    /// <summary>Longest amount (in characters) that still goes into the column; longer ones stay in the line.</summary>
    public const int MaxLength = 9;

    /// <summary>Words that join two numbers into a range ("2 bis 3", "2 to 3", "2 a 3") or a multiple ("2 x 200 g").</summary>
    private static readonly HashSet<string> RangeWords = new(["-", "–", "bis", "to", "a", "o", "or", "oder", "x", "×"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Units that may follow the number, in the languages of the portals (de, en, es). The
    /// line's stored unit always counts too, so an unlisted one still lands in the column.
    /// </summary>
    private static readonly HashSet<string> Units = new(
    [
        "g", "kg", "mg", "ml", "cl", "dl", "l",
        "el", "tl", "msp", "prise", "prisen", "bund", "stück", "stk", "zehe", "zehen", "schnitz", "schnitze", "dose", "dosen", "büchse", "büchsen",
        "becher", "pck", "packung", "packungen", "päckchen", "flasche", "flaschen", "beutel", "tasse", "tassen",
        "glas", "gläser", "scheibe", "scheiben", "stange", "stangen", "blatt", "handvoll", "tropfen", "kugel",
        "kugeln", "würfel", "knolle", "knollen", "kopf", "köpfe", "zweig", "zweige",
        "cup", "cups", "tbsp", "tsp", "oz", "lb", "lbs", "pinch", "clove", "cloves", "can", "cans", "slice", "slices",
        "cucharada", "cucharadas", "cucharadita", "cucharaditas", "taza", "tazas", "pizca", "diente", "dientes",
        "lata", "latas", "rebanada", "rebanadas", "sobre", "sobres",
    ],
    StringComparer.OrdinalIgnoreCase);

    /// <summary>"Pack" is a unit only when the line was stored with one: "1 Pack Choi" is the cabbage.</summary>
    private static readonly HashSet<string> PackWords = new(["pack", "packs"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The amount at the start of <paramref name="line"/> and the rest, or (null, line) when the
    /// line has no leading amount ("Salz") or nothing would remain after it.
    /// </summary>
    /// <param name="line">The line as it is shown, already scaled to "Today for".</param>
    /// <param name="unit">The line's stored unit, if any (counts as a unit even when unlisted).</param>
    /// <param name="restMayBeEmpty">true for the first part of an adapted line, whose name follows in the next part.</param>
    public static (string? Amount, string Name) Split(string line, string? unit = null, bool restMayBeEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(line);
        // Any run of whitespace (double spaces, the non-breaking space of scraped text) is one gap.
        var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var trailing = line.Length > 0 && char.IsWhiteSpace(line[^1]) ? " " : "";
        var taken = 0;
        var glued = false;
        while (taken < tokens.Length)
        {
            var token = tokens[taken];
            if (IsNumber(token))
            {
                taken++;
                continue;
            }

            // "200g", "1 1/2EL": a number with its unit glued on ends the amount.
            if (GluedUnit(token, unit))
            {
                taken++;
                glued = true;
                break;
            }

            // "2 bis 3": a range word only between two numbers.
            if (taken > 0 && RangeWords.Contains(token) && taken + 1 < tokens.Length && IsNumber(tokens[taken + 1]))
            {
                taken += 2;
                continue;
            }

            break;
        }

        if (taken == 0)
        {
            return (null, line);
        }

        if (!glued && taken < tokens.Length && IsUnit(tokens[taken], unit))
        {
            taken++;
        }

        // "1 EL, gehackt": the separator after the unit belongs to neither column.
        var amount = string.Join(' ', tokens[..taken]).TrimEnd(Separators);
        var rest = string.Join(' ', tokens[taken..]);
        rest = rest.Length > 0 ? rest + trailing : rest;
        return (rest.Length == 0 && !restMayBeEmpty) || amount.Length > MaxLength ? (null, line) : (amount, rest);
    }

    /// <summary>Punctuation that may follow a unit ("1 EL, gehackt"); not part of the amount.</summary>
    private static readonly char[] Separators = [',', ';', ':'];

    private static bool IsUnit(string token, string? unit)
    {
        var word = UnitWord(token);
        return word.Length > 0
            && (Units.Contains(word)
                || (unit is { Length: > 0 } && string.Equals(word, unit.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase))
                || (PackWords.Contains(word) && string.Equals(unit?.Trim(), "packung", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The unit without a trailing dot or separator ("EL," → "EL", "Bl." → "Bl").</summary>
    private static string UnitWord(string token) => token.TrimEnd(Separators).TrimEnd('.');

    /// <summary>Length of the number a token starts with ("200g" → 3, "1,5l" → 3); 0 when it starts otherwise.</summary>
    internal static int NumberLength(string token)
    {
        var digits = 0;
        while (digits < token.Length && (char.IsAsciiDigit(token[digits]) || token[digits] is '.' or ','))
        {
            digits++;
        }

        return digits;
    }

    /// <summary>
    /// True when token <paramref name="i"/> is the line's first number and follows "je" ("je 1 gelbe
    /// und rote Peperoni", "ca. je 1 EL Petersilie und Dill").
    /// </summary>
    internal static bool IsEach(string[] tokens, int i) =>
        i > 0 && tokens[i - 1].Equals("je", StringComparison.OrdinalIgnoreCase)
        && HasNumber(tokens[i]) && !tokens[..i].Any(HasNumber);

    /// <summary>True when the token holds a digit or a fraction sign.</summary>
    internal static bool HasNumber(string token) => token.Any(c => char.IsDigit(c) || FractionSigns.Value(c) is not null);

    private static bool GluedUnit(string token, string? unit)
    {
        // Digits, decimal marks and a fraction slash ("200g", "1,5l", "1/2EL").
        var digits = 0;
        while (digits < token.Length && (char.IsAsciiDigit(token[digits]) || token[digits] is '.' or ',' or '/'))
        {
            digits++;
        }

        return digits > 0 && digits < token.Length && IsNumber(token[..digits]) && IsUnit(token[digits..], unit);
    }

    /// <summary>A whole number, decimal, fraction ("1/2", "½") or a range in one token ("2-3").</summary>
    private static bool IsNumber(string token)
    {
        if (token.Length == 0)
        {
            return false;
        }

        if (IsFraction(token))
        {
            return true;
        }

        // Each end of a range may be a fraction sign too: "½–3", "¼–½" (Portions.ScaleLine writes "1 ½–3").
        var dash = token.IndexOfAny(['-', '–', '/']);
        return dash > 0 && dash < token.Length - 1
            ? IsEnd(token[..dash]) && IsEnd(token[(dash + 1)..])
            : IsPlain(token);
    }

    private static bool IsEnd(string part) => IsPlain(part) || IsFraction(part);

    private static bool IsFraction(string token) => FractionSigns.Value(token) is not null;

    private static bool IsPlain(string token) =>
        token.Length > 0 && char.IsAsciiDigit(token[0])
        && double.TryParse(token.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);
}
