using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Appearance;

/// <summary>GET endpoint that stores the theme, accent, text size, plain language or measures choice and goes back (static SSR, no JS).</summary>
public static class ThemeEndpoints
{
    /// <summary>
    /// Maps <c>/appearance?mode=auto|hell|dunkel&amp;returnUrl=…</c> and
    /// <c>/appearance?accent=salbei|heidelbeere|pflaume|rande&amp;returnUrl=…</c> and
    /// <c>/appearance?text=auto|normal|gross|sehr-gross&amp;returnUrl=…</c> and
    /// <c>/appearance?plain=an|aus&amp;returnUrl=…</c> (plain language) and
    /// <c>/appearance?units=metrisch|us&amp;returnUrl=…</c> (measures, ADR 0080).
    /// </summary>
    public static IEndpointRouteBuilder MapThemeEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/appearance", (HttpContext ctx, string? mode, string? accent, string? text, string? plain, string? units, string? returnUrl) =>
        {
            if (units is not null)
            {
                var system = MeasurePreference.Parse(units);
                Store(ctx, MeasurePreference.CookieName, system == MeasureSystem.Metric ? null : MeasurePreference.Key(system));
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (plain is not null)
            {
                var isPlain = PlainLanguagePreference.Parse(plain);
                Store(ctx, PlainLanguagePreference.CookieName, isPlain ? PlainLanguagePreference.Key(isPlain) : null);
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (text is not null)
            {
                // Normal is stored too: on a phone set to large text it is a choice against "Automatic".
                Store(ctx, TextSizePreference.CookieName, TextSizePreference.ParseChoice(text) is { } size ? TextSizePreference.Key(size) : null);
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            if (accent is not null)
            {
                var color = AccentPreference.Parse(accent);
                Store(ctx, AccentPreference.CookieName, color == AccentColor.Blueberry ? null : AccentPreference.Key(color));
                return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
            }

            var theme = ThemePreference.Parse(mode);
            Store(ctx, ThemePreference.CookieName, theme == ThemeMode.Auto ? null : ThemePreference.Key(theme));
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
