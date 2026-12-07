using System.Globalization;

namespace DAOlicious.Data;

/// <summary>
/// Scales a recipe's amounts to the number of people cooked for (plain arithmetic on the
/// runtime path: the recipe's portions were stored at ingest, the head count comes from
/// "Today for"). Without known portions nothing is scaled and the recipe's own amounts stay.
/// </summary>
public static class Portions
{
    /// <summary>Most guests that can be added on top of the chosen people.</summary>
    public const int MaxGuests = 20;

    /// <summary>Largest number of portions a recipe can be set to.</summary>
    public const int MaxServings = 50;

    private static readonly CultureInfo Swiss = CultureInfo.GetCultureInfo("de-CH");

    /// <summary>Factor for the amounts: people / portions; 1 when the portions are unknown.</summary>
    public static double Factor(int? servings, int people) =>
        servings is > 0 && people > 0 ? (double)people / servings.Value : 1.0;

    /// <summary>
    /// The ingredient line with its amount scaled ("200 g Rahm" × 1.5 → "300 g Rahm"). The first
    /// number in the text that matches the stored amount is replaced, so the recipe's own
    /// wording, unit and language stay. Lines without a known amount ("Salz") stay as written.
    /// </summary>
    public static string ScaleLine(string rawText, double? amount, double factor)
    {
        ArgumentNullException.ThrowIfNull(rawText);
        if (amount is not > 0 || Math.Abs(factor - 1.0) < 0.001)
        {
            return rawText;
        }

        var tokens = rawText.Split(' ');
        for (var i = 0; i < tokens.Length; i++)
        {
            if (ScaleAt(tokens, i, amount.Value, factor) is { } scaled)
            {
                return scaled;
            }
        }

        return rawText;
    }

    /// <summary>
    /// Kitchen rounding: below 10 to quarters shown as fractions ("1 ½", "¾"), up to 100 to
    /// whole numbers, above to steps of 5 ("333.3 g" → "335").
    /// </summary>
    public static string FormatAmount(double value)
    {
        if (value <= 0)
        {
            return "0";
        }

        if (value >= 100)
        {
            return (Math.Round(value / 5, MidpointRounding.AwayFromZero) * 5).ToString("0", Swiss);
        }

        if (value >= 10)
        {
            return Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", Swiss);
        }

        var quarters = Math.Max(1, (int)Math.Round(value * 4, MidpointRounding.AwayFromZero));
        var whole = quarters / 4;
        var fraction = (quarters % 4) switch
        {
            1 => "¼",
            2 => "½",
            3 => "¾",
            _ => "",
        };
        return (whole, fraction) switch
        {
            (0, _) => fraction,
            (_, "") => whole.ToString(Swiss),
            _ => $"{whole} {fraction}",
        };
    }

    /// <summary>
    /// Rounding for the shopping list: like <see cref="FormatAmount"/>, but below 10 as a
    /// decimal with up to two places ("0.5 kg", "0.33 l"), which reads better on a list and in
    /// other apps (Bring!, messages).
    /// </summary>
    public static string FormatDecimal(double value) =>
        value is > 0 and < 10
            ? value.ToString("0.##", Swiss)
            : FormatAmount(value);

    /// <summary>Amount scaled by the factor, kept unrounded for the shopping list sums.</summary>
    public static double? Scale(double? amount, double factor) =>
        amount is { } a ? a * factor : null;

    /// <summary>The line with the amount at token <paramref name="i"/> scaled, or null when it is not the amount.</summary>
    private static string? ScaleAt(string[] tokens, int i, double amount, double factor)
    {
        string Join(string replacement, int length)
        {
            return string.Join(' ', [.. tokens[..i], replacement, .. tokens[(i + length)..]]);
        }

        // "1 ½" or "1 1/2" spans two tokens.
        if (i + 1 < tokens.Length && TryParseAmount(tokens.AsSpan(i, 2), out var two) && Matches(two, amount))
        {
            return Join(FormatAmount(amount * factor), 2);
        }

        if (TryParseToken(tokens[i], out var one))
        {
            return Matches(one, amount) ? Join(FormatAmount(amount * factor), 1) : null;
        }

        // A range "2-3" scales both ends; "200g" keeps its unit glued on.
        var token = tokens[i];
        var dash = token.IndexOfAny(['-', '–']);
        if (dash > 0 && TryParseToken(token[..dash], out var low) && TryParseToken(token[(dash + 1)..], out var high)
            && (Matches(low, amount) || Matches(high, amount)))
        {
            return Join($"{FormatAmount(low * factor)}–{FormatAmount(high * factor)}", 1);
        }

        var digits = 0;
        while (digits < token.Length && (char.IsAsciiDigit(token[digits]) || token[digits] is '.' or ','))
        {
            digits++;
        }

        return digits > 0 && digits < token.Length && char.IsLetter(token[digits])
            && TryParseToken(token[..digits], out var glued) && Matches(glued, amount)
            ? Join(FormatAmount(amount * factor) + token[digits..], 1)
            : null;
    }

    private static bool Matches(double value, double amount) => Math.Abs(value - amount) < 0.01;

    private static bool TryParseAmount(ReadOnlySpan<string> tokens, out double value)
    {
        value = 0;
        foreach (var token in tokens)
        {
            if (!TryParseToken(token, out var part))
            {
                return false;
            }

            value += part;
        }

        return true;
    }

    private static bool TryParseToken(string token, out double value)
    {
        value = token switch
        {
            "½" => 0.5,
            "¼" => 0.25,
            "¾" => 0.75,
            "⅓" => 1.0 / 3,
            "⅔" => 2.0 / 3,
            _ => double.NaN,
        };
        if (!double.IsNaN(value))
        {
            return true;
        }

        var slash = token.IndexOf('/', StringComparison.Ordinal);
        if (slash > 0
            && double.TryParse(token[..slash], NumberStyles.None, CultureInfo.InvariantCulture, out var top)
            && double.TryParse(token[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var bottom)
            && bottom > 0)
        {
            value = top / bottom;
            return true;
        }

        return double.TryParse(token.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }
}
