using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Appearance;

/// <summary>GET endpoint that stores the theme choice and goes back (static SSR, no JS).</summary>
public static class ThemeEndpoints
{
    /// <summary>Maps <c>/darstellung?modus=auto|hell|dunkel&amp;returnUrl=…</c>.</summary>
    public static IEndpointRouteBuilder MapThemeEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/darstellung", (HttpContext ctx, string? modus, string? returnUrl) =>
        {
            var mode = ThemePreference.Parse(modus);
            if (mode == ThemeMode.Auto)
            {
                ctx.Response.Cookies.Delete(ThemePreference.CookieName);
            }
            else
            {
                ctx.Response.Cookies.Append(ThemePreference.CookieName, ThemePreference.Key(mode), new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = ctx.Request.IsHttps,
                    MaxAge = TimeSpan.FromDays(365),
                });
            }

            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }
}
