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

    /// <summary>
    /// Whole portions to buy and cook for <paramref name="portions"/> eaten: rounded up, so
    /// 2.5 portions (two adults and a toddler, docs/plans/kids.md) buy 3.
    /// </summary>
    public static int ToBuy(double portions) => (int)Math.Ceiling(portions - 0.001);

    /// <summary>
    /// Factor for the amounts: portions eaten / the recipe's portions; 1 when the recipe's
    /// portions are unknown. Children count less than one portion (<see cref="PortionFactors"/>).
    /// </summary>
    public static double Factor(int? servings, double portions) =>
        servings is > 0 && portions > 0 ? portions / servings.Value : 1.0;

    /// <summary>
    /// The ingredient line with its amount scaled ("200 g Rahm" × 1.5 → "300 g Rahm"). The first
    /// number in the text that matches the stored amount is replaced, so the recipe's own
    /// wording, unit and language stay. Lines without a known amount ("Salz") stay as written.
    /// </summary>
    public static string ScaleLine(string rawText, double? amount, string? unit, double factor)
    {
        ArgumentNullException.ThrowIfNull(rawText);
        if (amount is not > 0 || Math.Abs(factor - 1.0) < 0.001)
        {
            return rawText;
        }

        var tokens = rawText.Split(' ');
        for (var i = 0; i < tokens.Length; i++)
        {
            if (ScaleAt(tokens, i, amount.Value, unit, factor) is { } scaled)
            {
                return scaled;
            }
        }

        return rawText;
    }

    /// <summary>
    /// Amount rounded the way it is bought and measured: whole pieces (eggs, cloves, cans) are
    /// rounded up; metric units keep decimals (steps of 5 from 100, whole from 10, one place
    /// from 1, two below); spoons and the like go to quarters.
    /// </summary>
    public static double Round(double value, string? unit)
    {
        return value <= 0
            ? 0
            : KindOf(unit) switch
            {
                UnitKind.Piece => Math.Max(1, Math.Ceiling(value - 0.01)),
                UnitKind.Metric => value switch
                {
                    >= 100 => Math.Round(value / 5, MidpointRounding.AwayFromZero) * 5,
                    >= 10 => Math.Round(value, MidpointRounding.AwayFromZero),
                    >= 1 => Math.Round(value, 1, MidpointRounding.AwayFromZero),
                    _ => Math.Max(0.01, Math.Round(value, 2, MidpointRounding.AwayFromZero)),
                },
                UnitKind.Measure => value >= 10
                    ? Math.Round(value, MidpointRounding.AwayFromZero)
                    : Math.Max(1, Math.Round(value * 4, MidpointRounding.AwayFromZero)) / 4,
                _ => value,
            };
    }

    /// <summary>
    /// <see cref="Round"/> as text: quarters as fractions for spoons and the like ("1 ½ EL"),
    /// decimals for metric units ("0.15 l"), whole numbers for pieces.
    /// </summary>
    public static string FormatAmount(double value, string? unit)
    {
        var rounded = Round(value, unit);
        if (KindOf(unit) != UnitKind.Measure || rounded >= 10)
        {
            return rounded.ToString("0.##", Swiss);
        }

        var quarters = (int)Math.Round(rounded * 4);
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

    /// <summary>Amount scaled by the factor and rounded like <see cref="Round"/>; unchanged at factor 1.</summary>
    public static double? Scale(double? amount, string? unit, double factor) =>
        amount is { } a && Math.Abs(factor - 1.0) >= 0.001 ? Round(a * factor, unit) : amount;

    private enum UnitKind
    {
        Piece = 0,
        Metric = 1,
        Measure = 2,
    }

    private static readonly HashSet<string> MetricUnits = new(["g", "kg", "mg", "ml", "cl", "dl", "l"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> PieceUnits = new(
    [
        "stück", "stk", "zehe", "zehen", "dose", "dosen", "becher", "packung", "pck", "flasche", "beutel", "tüte",
        "kugel", "würfel", "rolle", "glas", "kopf", "knolle", "stange", "scheibe",
    ],
    StringComparer.OrdinalIgnoreCase);

    private static UnitKind KindOf(string? unit)
    {
        var u = unit?.Trim().TrimEnd('.') ?? "";
        return u switch
        {
            "" => UnitKind.Piece,
            _ when PieceUnits.Contains(u) => UnitKind.Piece,
            _ when MetricUnits.Contains(u) => UnitKind.Metric,
            _ => UnitKind.Measure,
        };
    }

    /// <summary>The line with the amount at token <paramref name="i"/> scaled, or null when it is not the amount.</summary>
    private static string? ScaleAt(string[] tokens, int i, double amount, string? unit, double factor)
    {
        string Join(string replacement, int length)
        {
            return string.Join(' ', [.. tokens[..i], replacement, .. tokens[(i + length)..]]);
        }

        string Scaled(double value)
        {
            return FormatAmount(value * factor, unit);
        }

        // The written number may be in a larger unit than the stored amount: the ingest keeps
        // "1 kg" as 1000 g, so the "1" is compared converted to the stored unit as well.
        bool Is(double value, string? writtenUnit)
        {
            return Matches(value, amount) || Matches(value * Conversion(writtenUnit, unit), amount);
        }

        string? After(int length)
        {
            return i + length < tokens.Length ? tokens[i + length] : null;
        }

        var token = tokens[i];
        if (TryParseToken(token, out var one))
        {
            // "1 ½" / "1 1/2": the fraction belongs to the amount, also where older rows
            // stored only the whole number.
            if (i + 1 < tokens.Length && IsFraction(tokens[i + 1], out var part) && (Is(one + part, After(2)) || Is(one, After(2))))
            {
                return Join(Scaled(one + part), 2);
            }

            // "2 - 3" or "2 bis 3": both ends scale, the unit follows the upper end.
            var upper = double.NaN;
            var range = i + 2 < tokens.Length && tokens[i + 1] is "-" or "–" or "bis" or "to" or "a"
                && TryParseToken(tokens[i + 2], out upper);
            if (!Is(one, After(range ? 3 : 1)))
            {
                return null;
            }

            var scaled = range ? $"{Scaled(one)} {tokens[i + 1]} {Scaled(upper)}" : Scaled(one);
            return Join(scaled, range ? 3 : 1);
        }

        // A range "2-3" scales both ends; "200g" keeps its unit glued on.
        var dash = token.IndexOfAny(['-', '–']);
        if (dash > 0 && TryParseToken(token[..dash], out var low) && TryParseToken(token[(dash + 1)..], out var high)
            && (Is(low, After(1)) || Is(high, After(1))))
        {
            return Join($"{Scaled(low)}–{Scaled(high)}", 1);
        }

        var digits = 0;
        while (digits < token.Length && (char.IsAsciiDigit(token[digits]) || token[digits] is '.' or ','))
        {
            digits++;
        }

        return digits > 0 && digits < token.Length && char.IsLetter(token[digits])
            && TryParseToken(token[..digits], out var glued) && Is(glued, token[digits..])
            ? Join(Scaled(glued) + token[digits..], 1)
            : null;
    }

    /// <summary>
    /// Factor from the written unit to the stored one ("kg" written, "g" stored → 1000); 1 when
    /// the units are the same or not a larger metric unit of the stored one.
    /// </summary>
    private static double Conversion(string? written, string? stored)
    {
        var w = written?.Trim().TrimEnd('.', ',', ';', ')').ToUpperInvariant();
        return (w, stored?.Trim().ToUpperInvariant()) switch
        {
            ("KG", "G") => 1000,
            ("L", "ML") => 1000,
            ("DL", "ML") => 100,
            ("CL", "ML") => 10,
            _ => 1,
        };
    }

    private static bool IsFraction(string token, out double value) =>
        TryParseToken(token, out value) && value is > 0 and < 1;

    private static bool Matches(double value, double amount) => Math.Abs(value - amount) < 0.01;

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
