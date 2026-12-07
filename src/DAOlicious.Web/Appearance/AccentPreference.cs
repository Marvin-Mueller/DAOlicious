namespace DAOlicious.Web.Appearance;

/// <summary>Accent color chosen by the user; <see cref="Sage"/> is the app's own herb green.</summary>
public enum AccentColor
{
    /// <summary>Herb green (default).</summary>
    Sage = 0,

    /// <summary>Blueberry blue.</summary>
    Blueberry = 1,

    /// <summary>Plum.</summary>
    Plum = 2,

    /// <summary>Beetroot.</summary>
    Beetroot = 3,
}

/// <summary>
/// Reads and writes the accent choice (cookie, no server state). Only the accent changes;
/// surfaces, text and the traffic-light colors stay the same in every accent.
/// </summary>
public static class AccentPreference
{
    /// <summary>Cookie holding the accent key; absent means <see cref="AccentColor.Sage"/>.</summary>
    public const string CookieName = "dao-accent";

    /// <summary>All accents in the order the settings show them.</summary>
    public static IReadOnlyList<AccentColor> All { get; } =
        [AccentColor.Sage, AccentColor.Blueberry, AccentColor.Plum, AccentColor.Beetroot];

    /// <summary>Parses the query/cookie value; anything unknown is the default.</summary>
    public static AccentColor Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "HEIDELBEERE" or "BLUEBERRY" => AccentColor.Blueberry,
        "PFLAUME" or "PLUM" => AccentColor.Plum,
        "RANDE" or "BEETROOT" => AccentColor.Beetroot,
        _ => AccentColor.Sage,
    };

    /// <summary>Current choice of the request.</summary>
    public static AccentColor Resolve(HttpContext? ctx) =>
        Parse(ctx?.Request.Cookies[CookieName]);

    /// <summary>German value used in links and the cookie.</summary>
    public static string Key(AccentColor accent) => accent switch
    {
        AccentColor.Blueberry => "heidelbeere",
        AccentColor.Plum => "pflaume",
        AccentColor.Beetroot => "rande",
        AccentColor.Sage => "salbei",
        _ => "salbei",
    };

    /// <summary>Value for &lt;html data-accent&gt; (matches tokens.css); null keeps the default green.</summary>
    public static string? DataAttribute(AccentColor accent) => accent switch
    {
        AccentColor.Blueberry => "blueberry",
        AccentColor.Plum => "plum",
        AccentColor.Beetroot => "beetroot",
        AccentColor.Sage => null,
        _ => null,
    };

    /// <summary>Name of the accent in tokens.css (<c>--accent-…</c>), also for the swatch in the settings.</summary>
    public static string TokenName(AccentColor accent) => DataAttribute(accent) ?? "sage";
}
