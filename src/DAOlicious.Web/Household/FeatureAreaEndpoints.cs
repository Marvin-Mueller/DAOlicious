using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// <c>POST /profile/areas</c>: saves which areas of the app the household uses (ADR 0078),
/// from the settings page, and <c>POST /profile/areas/all</c>: ends settling in (ADR 0099).
/// Antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class FeatureAreaEndpoints
{
    /// <summary>The settings page and the form's target.</summary>
    public const string Path = "/profile/areas";

    /// <summary>Target of "Show everything".</summary>
    public const string AllPath = "/profile/areas/all";

    /// <summary>Set by js/app.js for the moment a page refreshes itself.</summary>
    public const string RefreshCookie = "dao-refresh";

    /// <summary>Form field of one switched-on area (repeated).</summary>
    public const string Field = "area";

    /// <summary>
    /// Hidden form field that says the area switches were part of the form, so a form with
    /// every switch off is read as "all off", and a form without them changes nothing.
    /// </summary>
    public const string Marker = "areas";

    /// <summary>Maps the endpoint.</summary>
    public static IEndpointRouteBuilder MapFeatureAreaEndpoints(this IEndpointRouteBuilder app)
    {
        // Back to the page itself: a switch saves on its own, the moved switch is the feedback.
        _ = app.MapPost(Path, (IFormCollection form, FeatureAreaStore areas) =>
        {
            if (form.ContainsKey(Marker))
            {
                areas.Save(FeatureAreaChoice.FromForm(form[Field]));
            }

            return Results.LocalRedirect(Path);
        });
        _ = app.MapPost(AllPath, (IFormCollection form, FeatureAreaStore areas) =>
        {
            areas.ShowEverything();
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString()));
        });
        return app;
    }

    /// <summary>
    /// Middleware for the start page: opening it lets the next part of the app join a new
    /// household (<see cref="FeatureAreaStore.Advance"/>), before the page and its stamp are made. Not
    /// when the open page refreshes itself, so nothing appears under somebody's eyes.
    /// </summary>
    public static IApplicationBuilder UseSettlingIn(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            if (HttpMethods.IsGet(ctx.Request.Method) && ctx.Request.Path == "/" && !ctx.Request.Cookies.ContainsKey(RefreshCookie))
            {
                ctx.RequestServices.GetRequiredService<FeatureAreaStore>().Advance();
            }

            await next(ctx).ConfigureAwait(false);
        });
}
