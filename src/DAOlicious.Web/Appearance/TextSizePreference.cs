namespace DAOlicious.Web.Appearance;

/// <summary>Text size chosen on this device; every size in <c>rem</c> follows the root size.</summary>
public enum TextSize
{
    /// <summary>The browser's own size (default, 100 %).</summary>
    Normal = 0,

    /// <summary>125 %.</summary>
    Large = 1,

    /// <summary>150 %.</summary>
    Larger = 2,
}

/// <summary>
/// Reads and writes the text size choice (cookie, no server state), a display preference per
/// device like theme and accent (plans/display-settings.md, wish 45b).
/// </summary>
public static class TextSizePreference
{
    /// <summary>Cookie holding the size key; absent means <see cref="TextSize.Normal"/>.</summary>
    public const string CookieName = "dao-text";

    /// <summary>All sizes in the order the settings show them.</summary>
    public static IReadOnlyList<TextSize> All { get; } = [TextSize.Normal, TextSize.Large, TextSize.Larger];

    /// <summary>Parses the query/cookie value; anything unknown is the default.</summary>
    public static TextSize Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "GROSS" or "LARGE" => TextSize.Large,
        "SEHR-GROSS" or "LARGER" => TextSize.Larger,
        _ => TextSize.Normal,
    };

    /// <summary>Current choice of the request.</summary>
    public static TextSize Resolve(HttpContext? ctx) =>
        Parse(ctx?.Request.Cookies[CookieName]);

    /// <summary>German value used in links and the cookie.</summary>
    public static string Key(TextSize size) => size switch
    {
        TextSize.Large => "gross",
        TextSize.Larger => "sehr-gross",
        TextSize.Normal => "normal",
        _ => "normal",
    };

    /// <summary>Value for &lt;html data-text&gt; (matches tokens.css); null keeps the browser's size.</summary>
    public static string? DataAttribute(TextSize size) => size switch
    {
        TextSize.Large => "large",
        TextSize.Larger => "larger",
        TextSize.Normal => null,
        _ => null,
    };
}
