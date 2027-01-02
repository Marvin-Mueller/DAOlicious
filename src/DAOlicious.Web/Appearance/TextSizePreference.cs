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
/// device like theme and accent (features/display-settings.md).
/// </summary>
public static class TextSizePreference
{
    /// <summary>Cookie holding the chosen size key; absent means "Automatic".</summary>
    public const string CookieName = "dao-text";

    /// <summary>
    /// Cookie with the size key that fits the text size set in the device's own settings, written
    /// by <c>js/text-size.js</c>; absent on devices that do not tell (then "Automatic" is Normal).
    /// </summary>
    public const string DeviceCookieName = "dao-text-device";

    /// <summary>Value for "no choice of my own" in links; it removes the cookie.</summary>
    public const string AutoKey = "auto";

    /// <summary>All sizes in the order the settings show them.</summary>
    public static IReadOnlyList<TextSize> All { get; } = [TextSize.Normal, TextSize.Large, TextSize.Larger];

    /// <summary>Parses the query/cookie value; anything unknown is the default.</summary>
    public static TextSize Parse(string? value) => ParseChoice(value) ?? TextSize.Normal;

    /// <summary>Like <see cref="Parse"/>, but <see langword="null"/> ("Automatic") for anything that names no size.</summary>
    public static TextSize? ParseChoice(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "GROSS" or "LARGE" => TextSize.Large,
        "SEHR-GROSS" or "LARGER" => TextSize.Larger,
        "NORMAL" => TextSize.Normal,
        _ => null,
    };

    /// <summary>The size to render: the person's choice, else the device's own, else Normal.</summary>
    public static TextSize Resolve(HttpContext? ctx) =>
        Choice(ctx) ?? Parse(ctx?.Request.Cookies[DeviceCookieName]);

    /// <summary>The person's own choice; <see langword="null"/> is "Automatic".</summary>
    public static TextSize? Choice(HttpContext? ctx) =>
        ParseChoice(ctx?.Request.Cookies[CookieName]);

    /// <summary>Whether this device tells its text size, so "Automatic" means something on it.</summary>
    public static bool CanFollowDevice(HttpContext? ctx) =>
        ParseChoice(ctx?.Request.Cookies[DeviceCookieName]) is not null;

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
