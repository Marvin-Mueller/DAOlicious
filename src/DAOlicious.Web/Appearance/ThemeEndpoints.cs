using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Appearance;

/// <summary>GET endpoint that stores the theme, accent, text size, plain language or measures choice and goes back (static SSR, no JS).</summary>
public static class ThemeEndpoints
{
    /// <summary>
    /// Maps <c>/darstellung?modus=auto|hell|dunkel&amp;returnUrl=…</c> and
    /// <c>/darstellung?akzent=salbei|heidelbeere|pflaume|rande&amp;returnUrl=…</c> and
    /// <c>/darstellung?text=normal|gross|sehr-gross&amp;returnUrl=…</c> and
    /// <c>/darstellung?einfach=an|aus&amp;returnUrl=…</c> (plain language) and
    /// <c>/darstellung?masse=metrisch|us&amp;returnUrl=…</c> (measures, ADR 0080).
    /// </summary>
    public static IEndpointRouteBuilder MapThemeEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/darstellung", (HttpContext ctx, string? modus, string? akzent, string? text, string? einfach, string? masse, string? returnUrl) =>
        {
            if (masse is not null)
            {
                var system = MeasurePreference.Parse(masse);
                Store(ctx, MeasurePreference.CookieName, system == MeasureSystem.Metric ? null : MeasurePreference.Key(system));
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (einfach is not null)
            {
                var plain = PlainLanguagePreference.Parse(einfach);
                Store(ctx, PlainLanguagePreference.CookieName, plain ? PlainLanguagePreference.Key(plain) : null);
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (text is not null)
            {
                var size = TextSizePreference.Parse(text);
                Store(ctx, TextSizePreference.CookieName, size == TextSize.Normal ? null : TextSizePreference.Key(size));
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (akzent is not null)
            {
                var accent = AccentPreference.Parse(akzent);
                Store(ctx, AccentPreference.CookieName, accent == AccentColor.Sage ? null : AccentPreference.Key(accent));
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            var mode = ThemePreference.Parse(modus);
            Store(ctx, ThemePreference.CookieName, mode == ThemeMode.Auto ? null : ThemePreference.Key(mode));
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }

    /// <summary>Stores a choice; a default choice (null) removes the cookie, so it never outlives a change of the default.</summary>
    private static void Store(HttpContext ctx, string cookie, string? value)
    {
        if (value is null)
        {
            ctx.Response.Cookies.Delete(cookie);
            return;
        }

        PreferenceCookie.Append(ctx, cookie, value);
    }
}
