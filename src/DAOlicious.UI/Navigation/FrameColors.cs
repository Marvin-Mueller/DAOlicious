using System.Text.RegularExpressions;

namespace DAOlicious.Web.Navigation;

/// <summary>A colour in both themes, as <c>#RRGGBB</c>.</summary>
public sealed record FrameColor(string Light, string Dark);

/// <summary>
/// The colours of the app's native frame, read from the web app's <c>css/tokens.css</c>
/// (ADR 0088, point 6), so the bars never carry a second copy of a colour.
/// </summary>
/// <param name="Accent">Active tab, back button and bar buttons.</param>
/// <param name="Text">Titles in the bars.</param>
/// <param name="TextQuiet">Tabs that are not active.</param>
/// <param name="Background">The page behind the content, and the bars on Android.</param>
public sealed partial record FrameColors(FrameColor Accent, FrameColor Text, FrameColor TextQuiet, FrameColor Background)
{
    /// <summary>Reads the colours from the text of <c>tokens.css</c>.</summary>
    /// <exception cref="FormatException">A token is missing or not a pair of plain colours.</exception>
    public static FrameColors FromTokens(string css)
    {
        // The first declaration counts: later ones belong to a chosen accent or theme.
        var tokens = Declaration().Matches(css)
            .GroupBy(m => m.Groups["name"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Groups["value"].Value.Trim(), StringComparer.Ordinal);
        return new(
            Read(tokens, "--color-accent"),
            Read(tokens, "--color-text"),
            Read(tokens, "--color-text-2"),
            Read(tokens, "--color-bg"));
    }

    private static FrameColor Read(Dictionary<string, string> tokens, string name)
    {
        var value = tokens.GetValueOrDefault(name);
        if (value is not null && Reference().Match(value) is { Success: true } reference)
        {
            value = tokens.GetValueOrDefault(reference.Groups["name"].Value);
        }

        return value is not null && Pair().Match(value) is { Success: true } pair
            ? new(pair.Groups["light"].Value, pair.Groups["dark"].Value)
            : throw new FormatException($"tokens.css has no light-dark colour for {name}.");
    }

    [GeneratedRegex(@"(?<name>--[a-z0-9-]+)\s*:(?<value>[^;]+);", RegexOptions.CultureInvariant)]
    private static partial Regex Declaration();

    [GeneratedRegex(@"^var\((?<name>--[a-z0-9-]+)\)$", RegexOptions.CultureInvariant)]
    private static partial Regex Reference();

    [GeneratedRegex(@"^light-dark\((?<light>#[0-9A-Fa-f]{6}),\s*(?<dark>#[0-9A-Fa-f]{6})\)$", RegexOptions.CultureInvariant)]
    private static partial Regex Pair();
}
