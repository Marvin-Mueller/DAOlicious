using System.Globalization;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Tests;

/// <summary>One colour with straight alpha; channels run from 0 to 1.</summary>
internal readonly record struct TokenColor(double R, double G, double B, double A = 1)
{
    public static readonly TokenColor Black = new(0, 0, 0);
    public static readonly TokenColor White = new(1, 1, 1);

    /// <summary>What the eye sees when this colour lies on an opaque one.</summary>
    public TokenColor Over(TokenColor below) => new(
        (R * A) + (below.R * (1 - A)),
        (G * A) + (below.G * (1 - A)),
        (B * A) + (below.B * (1 - A)));

    /// <summary>Contrast ratio of WCAG 2.2 (1 to 21) between two opaque colours.</summary>
    public static double Contrast(TokenColor a, TokenColor b)
    {
        var (x, y) = (a.Luminance, b.Luminance);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private double Luminance => (0.2126 * Linear(R)) + (0.7152 * Linear(G)) + (0.0722 * Linear(B));

    private static double Linear(double channel) =>
        channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
}

/// <summary>The setting a page is shown in, as far as colours depend on it.</summary>
/// <param name="Dark">Dark half of <c>light-dark()</c>.</param>
/// <param name="Accent">Value of <c>data-accent</c>; null is the default accent.</param>
/// <param name="MoreContrast">The device asks for more contrast.</param>
internal sealed record TokenSetting(bool Dark, string? Accent, bool MoreContrast)
{
    public override string ToString() =>
        $"{(Dark ? "dark" : "light")}, accent {Accent ?? "default"}{(MoreContrast ? ", more contrast" : "")}";
}

/// <summary>
/// Reads the colour tokens of tokens.css the way a browser does, for the syntax that file uses:
/// hex, rgb()/rgba(), transparent, var() and light-dark(). Anything else throws, so a new
/// notation cannot pass unchecked.
/// </summary>
internal sealed partial class TokenColors(string css)
{
    private const string MoreContrastQuery = "@media (prefers-contrast: more)";

    private readonly List<(string Media, string Selector, string Body)> _rules =
        [.. Rules(Comment().Replace(css, ""), "")];

    /// <summary>The accents a person can choose besides the default.</summary>
    public IReadOnlyList<string> Accents =>
        [.. _rules.Select(r => AccentSelector().Match(r.Selector)).Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct()];

    /// <summary>All tokens that apply in a setting, still as written.</summary>
    public IReadOnlyDictionary<string, string> Values(TokenSetting setting)
    {
        var values = new Dictionary<string, string>();
        foreach (var (media, selector, body) in _rules)
        {
            // The accent selector is more specific than :root, but no block sets the same token
            // as another one here, so file order is enough.
            var applies = (media.Length == 0 || (setting.MoreContrast && media == MoreContrastQuery))
                && (selector == ":root" || (setting.Accent is { } accent && selector == $":root[data-accent=\"{accent}\"]"));
            if (!applies)
            {
                continue;
            }

            foreach (Match declaration in Declaration().Matches(body))
            {
                values[declaration.Groups[1].Value] = declaration.Groups[2].Value.Trim();
            }
        }

        return values;
    }

    /// <summary>The colour a token has in a setting.</summary>
    public static TokenColor Resolve(string value, IReadOnlyDictionary<string, string> values, bool dark)
    {
        value = value.Trim();
        if (value == "transparent")
        {
            return new(0, 0, 0, 0);
        }

        if (value is ['#', ..] && value.Length == 7)
        {
            return new(Hex(value, 1), Hex(value, 3), Hex(value, 5));
        }

        var call = Function().Match(value);
        var arguments = call.Groups[2].Value;
        return call.Groups[1].Value switch
        {
            "var" when values.TryGetValue(arguments.Trim(), out var target) => Resolve(target, values, dark),
            "light-dark" when TopLevelComma(arguments) is var comma and > 0 =>
                Resolve(dark ? arguments[(comma + 1)..] : arguments[..comma], values, dark),
            "rgb" or "rgba" => Rgb(arguments),
            _ => throw new FormatException($"tokens.css: cannot read the colour \"{value}\"."),
        };
    }

    private static TokenColor Rgb(string arguments)
    {
        double[] parts = [.. arguments.Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries).Select(p => double.Parse(p, CultureInfo.InvariantCulture))];
        return new(parts[0] / 255, parts[1] / 255, parts[2] / 255, parts.Length > 3 ? parts[3] : 1);
    }

    private static double Hex(string value, int start) =>
        int.Parse(value.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;

    private static int TopLevelComma(string text)
    {
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            depth += text[i] switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth == 0 && text[i] == ',')
            {
                return i;
            }
        }

        return -1;
    }

    private static IEnumerable<(string Media, string Selector, string Body)> Rules(string css, string media)
    {
        for (var at = 0; css.IndexOf('{', at, StringComparison.Ordinal) is var open and >= 0;)
        {
            var (close, depth) = (open, 1);
            while (depth > 0)
            {
                depth += css[++close] switch { '{' => 1, '}' => -1, _ => 0 };
            }

            var (head, body) = (css[at..open].Trim(), css[(open + 1)..close]);
            at = close + 1;
            if (!head.StartsWith("@media", StringComparison.Ordinal))
            {
                yield return (media, head, body);
                continue;
            }

            foreach (var rule in Rules(body, head))
            {
                yield return rule;
            }
        }
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(--[\w-]+)\s*:\s*([^;]+);")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"^([\w-]+)\((.*)\)$", RegexOptions.Singleline)]
    private static partial Regex Function();

    [GeneratedRegex(@"^:root\[data-accent=""(\w+)""\]$")]
    private static partial Regex AccentSelector();
}
