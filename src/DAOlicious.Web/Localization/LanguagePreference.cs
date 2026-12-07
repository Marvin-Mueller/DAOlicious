using System.Globalization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Localization;

/// <summary>
/// Which language a request is shown in: the saved choice (cookie) or, on "automatic",
/// the browser's Accept-Language. No server state.
/// </summary>
public static class LanguagePreference
{
    /// <summary>Cookie holding the chosen language code; absent means automatic.</summary>
    public const string CookieName = "dao-lang";

    /// <summary>Value of the "automatic" choice in links.</summary>
    public const string AutoCode = "auto";

    private static readonly object ItemKey = new();

    /// <summary>The explicitly chosen language, or null for automatic.</summary>
    public static UiLanguage? Chosen(HttpContext? ctx) => UiLanguage.Find(ctx?.Request.Cookies[CookieName]);

    /// <summary>Language from the browser alone (shown next to "automatic").</summary>
    public static UiLanguage Detected(HttpContext? ctx) =>
        UiLanguage.FromAcceptLanguage(ctx?.Request.Headers.AcceptLanguage.ToString());

    /// <summary>Language of the request (cached per request).</summary>
    public static UiLanguage Resolve(HttpContext? ctx)
    {
        if (ctx is null)
        {
            return UiLanguage.German;
        }

        if (ctx.Items.TryGetValue(ItemKey, out var cached) && cached is UiLanguage known)
        {
            return known;
        }

        var lang = Chosen(ctx) ?? Detected(ctx);
        ctx.Items[ItemKey] = lang;
        return lang;
    }

    /// <summary>
    /// Sets the request culture so dates and numbers follow the UI language, and registers
    /// <see cref="Texts"/> per request.
    /// </summary>
    public static IServiceCollection AddUiTexts(this IServiceCollection services)
    {
        _ = services.AddHttpContextAccessor();
        _ = services.AddSingleton(_ => TextCatalog.Shared);
        _ = services.AddScoped(sp => new Texts(
            Resolve(sp.GetRequiredService<IHttpContextAccessor>().HttpContext),
            sp.GetRequiredService<TextCatalog>()));
        return services;
    }

    /// <summary>Middleware: culture of the request = culture of its UI language.</summary>
    public static IApplicationBuilder UseUiLanguage(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            var culture = Resolve(ctx).Culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            await next(ctx).ConfigureAwait(false);
        });

    /// <summary>Maps <c>/sprache?code=auto|de|de-CH|gsw-zh|gsw-be|en|es&amp;returnUrl=…</c>.</summary>
    public static IEndpointRouteBuilder MapLanguageEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/sprache", (HttpContext ctx, string? code, string? returnUrl) =>
        {
            if (UiLanguage.Find(code) is { } lang)
            {
                ctx.Response.Cookies.Append(CookieName, lang.Code, new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = ctx.Request.IsHttps,
                    MaxAge = TimeSpan.FromDays(365),
                });
            }
            else
            {
                ctx.Response.Cookies.Delete(CookieName);
            }

            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }
}
