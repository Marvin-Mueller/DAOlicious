using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Finds durations in a preparation step ("10 Minuten köcheln", "1 Std. 30 Min.",
/// "5–10 minutes", "una hora") so the cooking mode can offer them as timers (docs/features/cooking-mode.md).
/// Presentation only: deterministic text matching on the stored step, no lookup, no rating.
/// Steps come in German, English or Spanish (stored translations); dialects use German.
/// </summary>
public static partial class StepTimers
{
    /// <summary>Longest timer offered; longer times ("48 Stunden marinieren") are plans, not timers.</summary>
    public const int MaxSeconds = 24 * 60 * 60;

    /// <summary>The step split into plain text and durations, in order; joined they give the step again.</summary>
    public static IReadOnlyList<StepPart> Split(string step)
    {
        ArgumentNullException.ThrowIfNull(step);
        var parts = new List<StepPart>();
        var at = 0;
        foreach (Match match in Duration().Matches(step))
        {
            if (Seconds(match) is not { } seconds || seconds <= 0 || seconds > MaxSeconds)
            {
                continue;
            }

            if (match.Index > at)
            {
                parts.Add(new StepPart(step[at..match.Index], null));
            }

            parts.Add(new StepPart(match.Value, seconds));
            at = match.Index + match.Length;
        }

        if (at < step.Length)
        {
            parts.Add(new StepPart(step[at..], null));
        }

        return parts;
    }

    /// <summary>Duration in seconds; a range uses its lower end (check early, add time if needed).</summary>
    private static int? Seconds(Match match)
    {
        var first = Amount(match.Groups["n"].Value);
        if (first is null)
        {
            return null;
        }

        var total = first.Value * UnitSeconds(match.Groups["u"].Value);
        if (match.Groups["n2"].Success && Amount(match.Groups["n2"].Value) is { } extra)
        {
            total += extra * UnitSeconds(match.Groups["u2"].Value);
        }

        return (int)Math.Round(total);
    }

    /// <summary>"1 1/2", "2 ½", "3/4", "¼", "halbe", "zwei", "1,5" → their value; null when unknown.</summary>
    private static double? Amount(string text)
    {
        var parts = text.Trim().Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && Number(parts[0]) is { } whole && !IsWordAmount(parts[0])
            ? whole + Part(parts[1])
            : Part(string.Join(' ', parts));
    }

    /// <summary>A single amount without a whole part before it ("3/4", "1½", "¼", "halbe", "zwei", "1,5").</summary>
    private static double? Part(string value)
    {
        if (IsHalf(value))
        {
            return 0.5;
        }

        if (Fraction(value[^1]) is { } tail)
        {
            return value.Length == 1 ? tail : Number(value[..^1]) + tail;
        }

        var slash = value.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 && Number(value[..slash]) is { } top && Number(value[(slash + 1)..]) is > 0 and var bottom
            ? top / bottom
            : WordOrNumber(value);
    }

    private static double? Fraction(char c) => c switch
    {
        '½' => 0.5,
        '¼' => 0.25,
        '¾' => 0.75,
        _ => null,
    };

    private static bool IsWordAmount(string value) => Words.ContainsKey(value);

    private static bool IsHalf(string value) =>
        HalfWords.Any(h => value.StartsWith(h, StringComparison.OrdinalIgnoreCase));

    private static double? WordOrNumber(string value) => Words.TryGetValue(value, out var word) ? word : Number(value);

    private static double? Number(string value) =>
        double.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    /// <summary>Hours: h…, Std…/Stunde…; seconds: S… (Sekunden, seconds, segundos); else minutes.</summary>
    private static double UnitSeconds(string unit) => char.ToUpperInvariant(unit[0]) switch
    {
        'H' => 3600,
        'S' when unit.Length > 1 && char.ToUpperInvariant(unit[1]) == 'T' => 3600,
        'S' => 1,
        _ => 60,
    };

    private static readonly string[] HalfWords = ["halb", "half", "medi"];

    private static readonly Dictionary<string, double> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ein"] = 1,
        ["eine"] = 1,
        ["einer"] = 1,
        ["einen"] = 1,
        ["a"] = 1,
        ["an"] = 1,
        ["one"] = 1,
        ["un"] = 1,
        ["una"] = 1,
        ["uno"] = 1,
        ["zwei"] = 2,
        ["two"] = 2,
        ["dos"] = 2,
        ["drei"] = 3,
        ["three"] = 3,
        ["tres"] = 3,
        ["vier"] = 4,
        ["four"] = 4,
        ["cuatro"] = 4,
        ["f\u00fcnf"] = 5, // escaped: no German letters in code literals
        ["five"] = 5,
        ["cinco"] = 5,
        ["zehn"] = 10,
        ["ten"] = 10,
        ["diez"] = 10,
    };

    /// <summary>Amount: mixed numbers (1 1/2, 2 ½), fractions (3/4, ¼), decimals, small number words, "halbe"/"half an"/"media".</summary>
    private const string AmountPattern =
        @"\d+\s+\d+/\d+|\d+\s*[½¼¾]|\d+/\d+|\d+(?:[.,]\d+)?|[½¼¾]|halbe[nr]?|half\s+an?|media|ein(?:e[nr]?)?|an?|one|un[ao]?|zwei|two|dos|drei|three|tres|vier|four|cuatro|f\u00fcnf|five|cinco|zehn|ten|diez";

    /// <summary>Units in German, English and Spanish; "h"/"min"/"sek" only as whole words.</summary>
    private const string UnitPattern =
        @"stunden?|std\.?|hours?|hrs?\.?|h|horas?|minuten?|minutes?|minutos?|mins?\.?|sekunden?|sek\.?|seconds?|secs?\.?|segundos?";

    /// <summary>
    /// "&lt;amount&gt; [- &lt;amount&gt;] &lt;unit&gt; [and &lt;minutes&gt;]"; the range's upper end is ignored.
    /// A match never starts right after a digit, letter or "/" (no "4 Stunde" out of "1/4 Stunde").
    /// </summary>
    [GeneratedRegex(
        @"(?<![\p{L}\d/])(?<n>" + AmountPattern + @")(?:\s*(?:-|–|bis|to|a|o|oder|or)\s*(?:" + AmountPattern + @"))?\s*(?<u>" + UnitPattern + @")(?![\p{L}])"
        + @"(?:\s*(?:und|and|y)?\s*(?<n2>\d+)\s*(?<u2>minuten?|minutes?|minutos?|mins?\.?)(?![\p{L}]))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexLimits.MatchMs)]
    private static partial Regex Duration();
}

/// <summary>A piece of a step: plain text, or a duration with its length in seconds.</summary>
public sealed record StepPart(string Text, int? Seconds);
