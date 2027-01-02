using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// Scales a recipe's amounts to the number of people cooked for (plain arithmetic on the
/// runtime path: the recipe's portions were stored at ingest, the head count comes from
/// "Today for"). Without known portions nothing is scaled and the recipe's own amounts stay.
/// </summary>
public static partial class Portions
{
    /// <summary>Most guests that can be added on top of the chosen people.</summary>
    public const int MaxGuests = 20;

    /// <summary>Largest number of portions a recipe can be set to.</summary>
    public const int MaxServings = 50;

    /// <summary>
    /// What the household's number of portions stores: nothing when it is the recipe's own, so a
    /// later import with a better number still applies.
    /// </summary>
    /// <param name="servings">The household's number, or null to go back to the recipe's.</param>
    /// <param name="written">The recipe's own number, if it names one.</param>
    public static int? Correction(int? servings, int? written) => servings == written ? null : servings;

    private static readonly CultureInfo Swiss = CultureInfo.GetCultureInfo("de-CH");

    /// <summary>
    /// Whole portions to buy and cook for <paramref name="portions"/> eaten: rounded up, so
    /// 2.5 portions (two adults and a toddler, docs/features/kids.md) buy 3.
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
                return SmallerUnit(scaled);
            }
        }

        return rawText;
    }

    /// <summary>"0.13 kg" → "130 g", "0.38 l" → "380 ml": below one kilo or litre the line reads in the unit a scale or jug shows.</summary>
    private static string SmallerUnit(string line) =>
        BelowOne().Replace(line, m =>
        {
            var value = double.Parse("0." + m.Groups["n"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * 1000;
            var small = m.Groups["u"].Value.Equals("kg", StringComparison.OrdinalIgnoreCase) ? "g" : "ml";
            return FormatAmount(value, small) + m.Groups["gap"].Value + small;
        });

    [GeneratedRegex(@"(?<![\d.,\-–/])\b0[.,](?<n>\d+)(?<gap>\s?)(?<u>kg|l)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BelowOne();

    /// <summary>
    /// Amount rounded the way it is bought and measured: whole pieces (eggs, cloves, cans) are
    /// rounded up; metric units go to steps a scale or jug shows (steps of 5 from 20, whole
    /// from 10, halves from 1, two places below); spoons and the like go to quarters, a pinch stays whole.
    /// </summary>
    public static double Round(double value, string? unit)
    {
        return value <= 0
            ? 0
            : KindOf(unit) switch
            {
                UnitKind.Piece => Math.Max(1, Math.Ceiling(value - 0.01)),
                UnitKind.Metric => RoundMetric(value * BaseFactor(unit)) / BaseFactor(unit),
                UnitKind.Measure when IsPinch(unit) => Math.Max(1, Math.Round(value, MidpointRounding.AwayFromZero)),
                UnitKind.Measure => value >= 10
                    ? Math.Round(value, MidpointRounding.AwayFromZero)
                    : Math.Max(1, Math.Round(value * 4, MidpointRounding.AwayFromZero)) / 4,
                _ => value,
            };
    }

    /// <summary>Grams or millilitres to the steps a scale or jug shows.</summary>
    private static double RoundMetric(double value) => value switch
    {
        >= 20 => Math.Round(value / 5, MidpointRounding.AwayFromZero) * 5,
        >= 10 => Math.Round(value, MidpointRounding.AwayFromZero),
        >= 1 => Math.Round(value * 2, MidpointRounding.AwayFromZero) / 2,
        _ => Math.Max(0.01, Math.Round(value, 2, MidpointRounding.AwayFromZero)),
    };

    /// <summary>How many g or ml one of the unit is (kg and l 1000, dl 100, cl 10), so larger units round like their grams.</summary>
    private static double BaseFactor(string? unit) => unit?.Trim().TrimEnd('.').ToUpperInvariant() switch
    {
        "KG" or "L" => 1000,
        "DL" => 100,
        "CL" => 10,
        _ => 1,
    };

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

    /// <summary>
    /// A summed amount for the shopping list: exact, except that quarters of spoons and the like are
    /// fractions as in the recipe ("¾ EL"), and part of a pinch is a pinch.
    /// </summary>
    public static string SumText(double value, string? unit)
    {
        var exact = IsPinch(unit) ? Round(value, unit) : value;
        return KindOf(unit) == UnitKind.Measure && Math.Abs(Round(exact, unit) - exact) < 0.001
            ? FormatAmount(exact, unit)
            : exact.ToString("0.##", Swiss);
    }

    /// <summary>Amount scaled by the factor and rounded like <see cref="Round"/>; unchanged at factor 1.</summary>
    public static double? Scale(double? amount, string? unit, double factor) =>
        amount is { } a && Math.Abs(factor - 1.0) >= 0.001 ? Round(a * factor, unit) : amount;

    /// <summary>Nobody measures half a pinch.</summary>
    private static bool IsPinch(string? unit) => string.Equals(Bare(unit), "Prise", StringComparison.OrdinalIgnoreCase);

    private enum UnitKind
    {
        Piece = 0,
        Metric = 1,
        Measure = 2,
    }

    private static readonly HashSet<string> MetricUnits = new(["g", "kg", "mg", "ml", "cl", "dl", "l"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> PieceUnits = new(
    [
        "stück", "stk", "zehe", "zehen", "dose", "dosen", "becher", "packung", "pck", "flasche", "beutel", "tüte", "kistchen", "schale", "schnitz",
        "kugel", "würfel", "rolle", "glas", "kopf", "knolle", "stange", "scheibe",
    ],
    StringComparer.OrdinalIgnoreCase);

    /// <summary>The unit without spaces around it and the dot of an abbreviation.</summary>
    private static string Bare(string? unit) => unit?.Trim().TrimEnd('.') ?? "";

    private static UnitKind KindOf(string? unit)
    {
        var u = Bare(unit);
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
        // After "je" it is the amount of one food, the stored one counts them all ("je 1 gelbe
        // und rote Peperoni" are two).
        bool Is(double value, string? writtenUnit)
        {
            return IngredientAmount.IsEach(tokens, i) || Matches(value, amount) || Matches(value * Conversion(writtenUnit, unit), amount);
        }

        string? After(int length)
        {
            return i + length < tokens.Length ? tokens[i + length] : null;
        }

        // "1.000 g": in front of grams and millilitres the dot groups thousands, as the ingest reads it.
        bool Written(string text, string? writtenUnit, out double value)
        {
            if (!TryParseToken(text, out value))
            {
                return false;
            }

            if (writtenUnit?.TrimEnd('.', ',', ';', ')') is "g" or "Gramm" or "ml" && Thousands().IsMatch(text))
            {
                value *= 1000;
            }

            return true;
        }

        var token = tokens[i];
        if (Written(token, RangeAt(tokens, i) ? After(3) : After(1), out var one))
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
                && Written(tokens[i + 2], After(3), out upper);
            if (!Is(one, After(range ? 3 : 1)))
            {
                return null;
            }

            var scaled = range ? $"{Scaled(one)} {tokens[i + 1]} {Scaled(upper)}" : Scaled(one);
            return Join(scaled, range ? 3 : 1);
        }

        // A range "2-3" scales both ends; "200g" keeps its unit glued on.
        var dash = token.IndexOfAny(['-', '–']);
        if (dash > 0 && Written(token[..dash], After(1), out var low) && Written(token[(dash + 1)..], After(1), out var high)
            && (Is(low, After(1)) || Is(high, After(1))))
        {
            return Join($"{Scaled(low)}–{Scaled(high)}", 1);
        }

        var digits = IngredientAmount.NumberLength(token);
        return digits > 0 && digits < token.Length && char.IsLetter(token[digits])
            && Written(token[..digits], token[digits..], out var glued) && Is(glued, token[digits..])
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

    /// <summary>Whether "2 - 3" or "2 bis 3" starts at token <paramref name="i"/>: a joiner, then a number.</summary>
    private static bool RangeAt(string[] tokens, int i) =>
        i + 2 < tokens.Length && tokens[i + 1] is "-" or "–" or "bis" or "to" or "a" && TryParseToken(tokens[i + 2], out _);

    [GeneratedRegex(@"^[1-9]\d{0,2}\.\d{3}$")]
    private static partial Regex Thousands();

    private static bool IsFraction(string token, out double value) =>
        TryParseToken(token, out value) && value is > 0 and < 1;

    private static bool Matches(double value, double amount) => Math.Abs(value - amount) < 0.01;

    private static bool TryParseToken(string token, out double value)
    {
        if (FractionSigns.Value(token) is { } sign)
        {
            value = sign;
            return true;
        }

        // "1⅖": the sign glued onto the whole number, one amount for the ingest as well.
        if (token.Length > 1 && FractionSigns.Value(token[^1]) is { } part
            && int.TryParse(token[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var whole))
        {
            value = whole + part;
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
