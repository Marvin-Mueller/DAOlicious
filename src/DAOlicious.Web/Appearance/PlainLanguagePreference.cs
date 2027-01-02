namespace DAOlicious.Web.Appearance;

/// <summary>
/// Plain language switch of this device (cookie, no server state; docs/features/display-settings.md,
/// point 4). When on, <see cref="Localization.Texts"/> shows the <c>Key.Plain</c> version of a
/// text where one exists. Words change, never verdicts or reasons.
/// </summary>
public static class PlainLanguagePreference
{
    /// <summary>Cookie holding "an" when plain language is on; absent means off.</summary>
    public const string CookieName = "dao-plain";

    /// <summary>Parses the query/cookie value; anything but an "on" value is off.</summary>
    public static bool Parse(string? value) => value?.Trim().ToUpperInvariant() is "AN" or "ON" or "EINFACH" or "1";

    /// <summary>Current choice of the request.</summary>
    public static bool Resolve(HttpContext? ctx) => Parse(ctx?.Request.Cookies[CookieName]);

    /// <summary>German value used in links and the cookie.</summary>
    public static string Key(bool on) => on ? "an" : "aus";
}
