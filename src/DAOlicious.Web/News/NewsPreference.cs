using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.News;

/// <summary>
/// Per-browser memory for "News" and the tours, all in cookies (no server state,
/// read during server rendering so nothing pops in after load):
/// <c>dao-news</c> what was seen, <c>dao-news-hint</c> = "aus" when the hint is switched
/// off, <c>dao-tours</c> finished tours (written by js/tour.js).
/// </summary>
public static class NewsPreference
{
    /// <summary>Seen marker (<see cref="SeenMarker"/>); absent = first visit.</summary>
    public const string SeenCookie = "dao-news";

    /// <summary>"aus" when the person switched the hint off.</summary>
    public const string HintCookie = "dao-news-hint";

    /// <summary>Finished or skipped tours, ids joined with "."; set by js/tour.js.</summary>
    public const string ToursCookie = "dao-tours";

    private const string Off = "aus";

    /// <summary>What this browser has seen, or null on a first visit.</summary>
    public static SeenMarker? Seen(HttpContext? ctx) => SeenMarker.Parse(ctx?.Request.Cookies[SeenCookie]);

    /// <summary>False when the person switched the hint off in the settings.</summary>
    public static bool HintEnabled(HttpContext? ctx) => ctx?.Request.Cookies[HintCookie] != Off;

    /// <summary>Tours this browser has finished or skipped.</summary>
    public static IReadOnlySet<string> ToursDone(HttpContext? ctx) =>
        (ctx?.Request.Cookies[ToursCookie] ?? "").Split('.', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Maps <c>/neuigkeiten/gesehen?returnUrl=…</c> (marks everything as seen, also ends
    /// the first-visit offer) and <c>/neuigkeiten/hinweis?an=1&amp;returnUrl=…</c>
    /// (switch from the settings; a missing <c>an</c> switches the hint off).
    /// Plain GET links/forms like <c>/darstellung</c>: work without JS, enhanced navigation
    /// follows the redirect without a visible reload.
    /// </summary>
    public static IEndpointRouteBuilder MapNewsEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/neuigkeiten/gesehen", (HttpContext ctx, string? returnUrl) =>
        {
            MarkAllSeen(ctx);
            // The card's buttons lead into a tour (?tour=…), so the tour query stays.
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl, keepTour: true));
        });

        _ = app.MapGet("/neuigkeiten/hinweis", (HttpContext ctx, string? an, string? returnUrl) =>
        {
            if (an is "1" or "true")
            {
                ctx.Response.Cookies.Delete(HintCookie);
            }
            else
            {
                Append(ctx, HintCookie, Off);
            }

            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }

    /// <summary>
    /// True when this browser finished the first-visit tour but never got a "seen" marker:
    /// the tour was started from the settings, not from the card. Without a marker the
    /// card stays hidden for good (no intro after the tour, and no news after updates).
    /// </summary>
    public static bool NeedsBaseline(string? seenCookie, string? toursCookie) =>
        SeenMarker.Parse(seenCookie) is null
        && (toursCookie ?? "").Split('.', StringSplitOptions.RemoveEmptyEntries).Contains(Tours.Start.Id, StringComparer.Ordinal);

    /// <summary>
    /// Middleware: after the first-visit tour, everything up to now counts as seen, so the
    /// card returns with the next update. Only reads cookies, sets one at most once.
    /// </summary>
    public static IApplicationBuilder UseNewsBaseline(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            if (NeedsBaseline(ctx.Request.Cookies[SeenCookie], ctx.Request.Cookies[ToursCookie]))
            {
                MarkAllSeen(ctx);
            }

            await next(ctx).ConfigureAwait(false);
        });

    private static void MarkAllSeen(HttpContext ctx)
    {
        var news = NewsCatalog.Shared;
        if (news.Latest is { } latest)
        {
            Append(ctx, SeenCookie, new SeenMarker(latest, news.LatestKeys.ToHashSet(StringComparer.Ordinal)).Serialize());
        }
    }

    private static void Append(HttpContext ctx, string name, string value) =>
        ctx.Response.Cookies.Append(name, value, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = ctx.Request.IsHttps,
            MaxAge = TimeSpan.FromDays(400),
        });
}
