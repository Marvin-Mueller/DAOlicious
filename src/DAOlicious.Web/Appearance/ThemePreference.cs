namespace DAOlicious.Web.Appearance;

/// <summary>Color theme chosen by the user; <see cref="Auto"/> follows the phone setting.</summary>
public enum ThemeMode
{
    /// <summary>Follow prefers-color-scheme (default).</summary>
    Auto = 0,

    /// <summary>Always light.</summary>
    Light = 1,

    /// <summary>Always dark.</summary>
    Dark = 2,
}

/// <summary>Reads and writes the theme choice (cookie, no server state).</summary>
public static class ThemePreference
{
    /// <summary>Cookie holding "hell" or "dunkel"; absent means Auto.</summary>
    public const string CookieName = "dao-theme";

    /// <summary>Parses the German query/cookie value; anything unknown is Auto.</summary>
    public static ThemeMode Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "HELL" or "LIGHT" => ThemeMode.Light,
        "DUNKEL" or "DARK" => ThemeMode.Dark,
        _ => ThemeMode.Auto,
    };

    /// <summary>Current choice of the request.</summary>
    public static ThemeMode Resolve(HttpContext? ctx) =>
        Parse(ctx?.Request.Cookies[CookieName]);

    /// <summary>Value for &lt;html data-theme&gt;; null lets CSS follow the system.</summary>
    public static string? DataAttribute(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => "light",
        ThemeMode.Dark => "dark",
        ThemeMode.Auto => null,
        _ => null,
    };

    /// <summary>German value used in links and the cookie.</summary>
    public static string Key(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => "hell",
        ThemeMode.Dark => "dunkel",
        ThemeMode.Auto => "auto",
        _ => "auto",
    };
}
