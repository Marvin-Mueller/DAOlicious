namespace DAOlicious.Web.Security;

/// <summary>
/// Long-lived preference cookies of this browser (language, theme, "What's new", notes put
/// off, chosen chains): one place for their attributes, so every preference is HttpOnly,
/// SameSite=Lax, Secure over HTTPS and essential (no consent needed, nothing tracked).
/// </summary>
public static class PreferenceCookie
{
    /// <summary>Default lifetime: browsers cap cookies at 400 days.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(400);

    /// <summary>Sets the preference cookie <paramref name="name"/> to <paramref name="value"/>.</summary>
    /// <param name="ctx">The current request.</param>
    /// <param name="name">Cookie name.</param>
    /// <param name="value">Cookie value.</param>
    /// <param name="maxAge">Lifetime; <see cref="MaxAge"/> when omitted.</param>
    public static void Append(HttpContext ctx, string name, string value, TimeSpan? maxAge = null)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ctx.Response.Cookies.Append(name, value, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = ctx.Request.IsHttps,
            MaxAge = maxAge ?? MaxAge,
        });
    }
}
