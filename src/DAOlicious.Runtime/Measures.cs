using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>The measures amounts are shown in (a display choice per device, ADR 0080).</summary>
public enum MeasureSystem
{
    /// <summary>Grams, millilitres and °C: how every recipe is stored (default).</summary>
    Metric = 0,

    /// <summary>Ounces, pounds, cups, tablespoons, teaspoons and °F.</summary>
    Us = 1,
}

/// <summary>The US unit words in the language shown ("cup"/"cups", "tbsp"; German "Cup", "EL").</summary>
public sealed record UsUnitNames(string Cup, string Cups, string Tablespoon, string Teaspoon, string Ounce, string Pound);

/// <summary>
/// Shows an amount in the chosen measures ("300 g" → "10 ½ oz", "1 cup" → "235 ml") and oven
/// temperatures in °C or °F. Presentation only, plain arithmetic on the text as it is shown:
/// stored recipes are German and metric (ADR 0080), the rating never sees this. Spoons, pinches
/// and pieces stay as they are; anything not understood comes back unchanged.
/// </summary>
public static partial class Measures
{
    private const double GramsPerOunce = 28.3495;
    private const double GramsPerPound = 453.592;
    private const double MlPerCup = 236.588;
    private const double MlPerTablespoon = 14.787;
    private const double MlPerTeaspoon = 4.929;
    private const double OuncesPerPound = 16;

    private enum Kind
    {
        Weight = 0,
        Volume = 1,
    }

    /// <summary>Units that can be converted: what they measure, how many g or ml one is, and whether it is metric.</summary>
    private static readonly Dictionary<string, (Kind Kind, double Base, bool Metric)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mg"] = (Kind.Weight, 0.001, true),
        ["g"] = (Kind.Weight, 1, true),
        ["kg"] = (Kind.Weight, 1000, true),
        ["ml"] = (Kind.Volume, 1, true),
        ["cl"] = (Kind.Volume, 10, true),
        ["dl"] = (Kind.Volume, 100, true),
        ["l"] = (Kind.Volume, 1000, true),
        ["oz"] = (Kind.Weight, GramsPerOunce, false),
        ["lb"] = (Kind.Weight, GramsPerPound, false),
        ["lbs"] = (Kind.Weight, GramsPerPound, false),
        ["cup"] = (Kind.Volume, MlPerCup, false),
        ["cups"] = (Kind.Volume, MlPerCup, false),
    };

    private static readonly HashSet<string> RangeWords = new(["-", "–", "bis", "to", "a", "o", "or", "oder"], StringComparer.OrdinalIgnoreCase);

    private static readonly CultureInfo Swiss = CultureInfo.GetCultureInfo("de-CH");

    /// <summary>
    /// The amount column of a line ("300 g", "250-300 g", "1 ½ cups") in <paramref name="system"/>;
    /// unchanged when it is already in that system, has no convertible unit or cannot be read.
    /// </summary>
    public static string Convert(string amount, MeasureSystem system, UsUnitNames names)
    {
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentNullException.ThrowIfNull(names);
        if (!TryRead(amount, out var values, out var unit) || unit.Metric == (system == MeasureSystem.Metric))
        {
            return amount;
        }

        var grams = values.Select(v => v * unit.Base).ToArray();
        var converted = system == MeasureSystem.Metric ? ToMetric(grams, unit.Kind) : ToUs(grams, unit.Kind, names);
        return converted ?? amount;
    }

    /// <summary>Oven temperatures in a step ("bei 180 °C backen") in the system's scale, rounded the way ovens are set.</summary>
    public static string ConvertTemperatures(string text, MeasureSystem system)
    {
        ArgumentNullException.ThrowIfNull(text);
        var target = system == MeasureSystem.Us ? "F" : "C";
        return Temperature().Replace(text, match =>
        {
            var scale = match.Groups["scale"].Value.ToUpperInvariant();
            if (scale == target)
            {
                return match.Value;
            }

            var low = Degrees(int.Parse(match.Groups["low"].Value, CultureInfo.InvariantCulture), target);
            var high = match.Groups["high"].Success
                ? $"–{Degrees(int.Parse(match.Groups["high"].Value, CultureInfo.InvariantCulture), target)}"
                : "";
            return $"{low}{high} °{target}";
        });
    }

    /// <summary>One temperature converted and rounded: °F to 25 from 300 (350, 375, 400), °C to 10 from 100 (180, 190).</summary>
    private static int Degrees(int value, string target)
    {
        if (target == "F")
        {
            var f = (value * 9.0 / 5) + 32;
            return f >= 300 ? RoundTo(f, 25) : RoundTo(f, 5);
        }

        var c = (value - 32) * 5.0 / 9;
        return c >= 100 ? RoundTo(c, 10) : RoundTo(c, 5);
    }

    private static int RoundTo(double value, int step) => (int)(Math.Round(value / step, MidpointRounding.AwayFromZero) * step);

    private static string ToMetric(double[] values, Kind kind)
    {
        var unit = kind == Kind.Weight ? "g" : "ml";
        return Join(values.Select(v => Portions.FormatAmount(v, unit)), unit);
    }

    private static string? ToUs(double[] values, Kind kind, UsUnitNames names)
    {
        var (size, name) = UsUnit(values[^1], kind, names);
        var shown = values.Select(v => Kitchen(v / size)).ToArray();
        return shown.Any(s => s is null) ? null : Join(shown, name);
    }

    /// <summary>The US unit for an amount, chosen by its upper end (g or ml): pounds from 16 oz, teaspoons below 15 ml, tablespoons below 60 ml, else cups.</summary>
    private static (double Size, string Name) UsUnit(double upper, Kind kind, UsUnitNames names)
    {
        if (kind == Kind.Weight)
        {
            return upper / GramsPerOunce >= OuncesPerPound ? (GramsPerPound, names.Pound) : (GramsPerOunce, names.Ounce);
        }

        if (upper < 15)
        {
            return (MlPerTeaspoon, names.Teaspoon);
        }

        return upper < 60 ? (MlPerTablespoon, names.Tablespoon) : (MlPerCup, upper / MlPerCup > 1.1 ? names.Cups : names.Cup);
    }

    private static string Join(IEnumerable<string?> values, string unit) => $"{string.Join('–', values)} {unit}";

    /// <summary>A US amount as cooks write it: whole numbers from 10, else whole and the nearest ¼ or ⅓; null when it would be 0.</summary>
    private static string? Kitchen(double value)
    {
        if (value >= 10)
        {
            return Math.Round(value, MidpointRounding.AwayFromZero).ToString(Swiss);
        }

        (double Part, string Text)[] parts = [(0, ""), (0.25, "¼"), (1.0 / 3, "⅓"), (0.5, "½"), (2.0 / 3, "⅔"), (0.75, "¾"), (1, "")];
        var whole = Math.Floor(value);
        var (part, text) = parts.MinBy(p => Math.Abs(value - whole - p.Part));
        whole += part >= 1 ? 1 : 0;
        return (whole, text) switch
        {
            (0, "") => null,
            (0, _) => text,
            (_, "") => whole.ToString(Swiss),
            _ => $"{whole.ToString(Swiss)} {text}",
        };
    }

    /// <summary>Reads "1 ½ cups", "250-300 g", "2 bis 3 dl", "200g" into the numbers (one, or both ends of a range) and the unit.</summary>
    private static bool TryRead(string amount, out double[] values, out (Kind Kind, double Base, bool Metric) unit)
    {
        values = [];
        unit = default;
        var tokens = amount.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (tokens.Count == 0)
        {
            return false;
        }

        // "200g": the unit glued on.
        var last = tokens[^1].TrimEnd('.', ',', ';', ':');
        var digits = IngredientAmount.NumberLength(last);
        if (digits > 0 && digits < last.Length)
        {
            tokens[^1] = last[..digits];
            tokens.Add(last[digits..]);
            last = tokens[^1];
        }

        if (tokens.Count < 2 || !Known.TryGetValue(last, out unit))
        {
            return false;
        }

        List<double> ends = [0];
        foreach (var token in tokens[..^1])
        {
            if (RangeWords.Contains(token))
            {
                ends.Add(0);
                continue;
            }

            var dash = token.IndexOfAny(['-', '–']);
            if (dash > 0 && Number(token[..dash]) is { } from && Number(token[(dash + 1)..]) is { } to)
            {
                ends[^1] += from;
                ends.Add(to);
                continue;
            }

            if (Number(token) is not { } value)
            {
                return false;
            }

            ends[^1] += value;
        }

        values = [.. ends];
        return ends.Count <= 2 && ends.All(v => v > 0);
    }

    private static double? Number(string token)
    {
        double? fraction = token switch
        {
            "½" => 0.5,
            "¼" => 0.25,
            "¾" => 0.75,
            "⅓" => 1.0 / 3,
            "⅔" => 2.0 / 3,
            "⅛" => 0.125,
            _ => null,
        };
        return fraction ?? Plain(token);
    }

    /// <summary>"2", "1,5", "1/2"; null for anything else.</summary>
    private static double? Plain(string token)
    {
        var slash = token.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 ? Fraction(token[..slash], token[(slash + 1)..]) : Decimal(token);
    }

    private static double? Fraction(string top, string bottom) =>
        double.TryParse(top, NumberStyles.None, CultureInfo.InvariantCulture, out var t)
        && double.TryParse(bottom, NumberStyles.None, CultureInfo.InvariantCulture, out var b)
        && b > 0
            ? t / b
            : null;

    private static double? Decimal(string token) =>
        double.TryParse(token.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    /// <summary>"180 °C", "180°C", "350° F", "180-200 °C".</summary>
    [GeneratedRegex(@"(?<![\d.,])(?<low>\d{2,3})(?:\s?[-–]\s?(?<high>\d{2,3}))?\s?°\s?(?<scale>[CF])\b")]
    private static partial Regex Temperature();
}
