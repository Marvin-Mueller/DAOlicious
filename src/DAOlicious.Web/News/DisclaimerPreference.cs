using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.News;

/// <summary>
/// "No medical promise" once per browser (principles: disclaimer once + info icon).
/// Cookie <c>dao-hinweis</c> = "ok" once the person confirmed it; read during server
/// rendering like <see cref="NewsPreference"/>, so nothing pops in after load. Until then
/// the card shows on the recipe list and recipe page and the "What's new" card waits,
/// so a first visit never stacks two cards.
/// </summary>
public static class DisclaimerPreference
{
    /// <summary>"ok" once the note was confirmed; absent = still to show.</summary>
    public const string Cookie = "dao-hinweis";

    private const string Ok = "ok";

    /// <summary>True once this browser confirmed the note.</summary>
    public static bool Confirmed(HttpContext? ctx) => ctx?.Request.Cookies[Cookie] == Ok;

    /// <summary>
    /// Maps <c>/hinweis/verstanden?returnUrl=…</c>: a plain GET link (works without JS,
    /// enhanced navigation follows the redirect without a visible reload).
    /// </summary>
    public static IEndpointRouteBuilder MapDisclaimerEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/hinweis/verstanden", (HttpContext ctx, string? returnUrl) =>
        {
            ctx.Response.Cookies.Append(Cookie, Ok, new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = ctx.Request.IsHttps,
                MaxAge = TimeSpan.FromDays(400),
            });
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }
}
