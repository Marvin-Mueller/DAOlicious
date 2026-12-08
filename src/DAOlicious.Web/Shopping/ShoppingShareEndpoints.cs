using DAOlicious.Data;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Diagnostics;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The shared shopping-list link for Bring!: turning it on and off (form posts behind the site
/// password) and the public, read-only page behind the token (reads the stored list only).
/// </summary>
public static class ShoppingShareEndpoints
{
    /// <summary>Background post from the "Open in Bring!" tap: turns the prepared link on.</summary>
    public const string BringPath = "/einkauf/bring";

    /// <summary>Back to the list with the share sheet open again (a fragment would not survive the redirect).</summary>
    public const string ShareSheetPath = $"{ShoppingEndpoints.PagePath}?{ShoppingEndpoints.ShareParam}=1";

    /// <summary>Maps the share routes.</summary>
    public static IEndpointRouteBuilder MapShoppingShareEndpoints(this IEndpointRouteBuilder app)
    {
        // The unused form parameter makes the endpoints antiforgery-validated like the others.
        // Sent by js/app.js from the app itself (its cookies, its login) while the tap opens
        // Bring! in a new tab with a plain GET; a new tab in an installed iPhone app has no cookies.
        _ = app.MapPost(BringPath, (IFormCollection _, HttpContext ctx, ShoppingShareStore share) =>
        {
            share.Enable(LanguagePreference.Resolve(ctx).Code);
            return Results.NoContent();
        });

        _ = app.MapPost("/einkauf/link-beenden", (IFormCollection _, ShoppingShareStore share) =>
        {
            share.Revoke();
            return Results.LocalRedirect(ShareSheetPath);
        });

        _ = app.MapGet($"{ShoppingSharePage.PathPrefix}/{{token}}", (
            string token, HttpContext ctx, ShoppingShareStore share, ShoppingListStore list, Household.HouseholdRegistry households) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            // Nobody is signed in here: the link itself says whose list it is (ADR 0036,
            // decision 6). The request's household first, then the further ones in turn.
            var active = share.Find(token);
            if (active is null && households.OwnerOfShareLink(token) is { } owner)
            {
                active = owner.Share.Find(token);
                list = owner.ShoppingList;
            }

            if (active is null)
            {
                return Results.NotFound();
            }

            // The household's language from when the link was made, not the fetcher's.
            var language = UiLanguage.Find(active.Language) ?? UiLanguage.German;
            var texts = Texts.For(language);
            var lines = ShoppingList.Merge(list.GetAll());
            var html = ShoppingSharePage.Html(texts["Shopping.Title"], language.HtmlLang, ShoppingSharePage.Ingredients(lines));
            return Results.Content(html, "text/html; charset=utf-8");
        });

        return app;
    }

    /// <summary>
    /// Below the public share path, errors (404, 405, ...) stay bare: the status-code pages
    /// would render the app shell, and that path is outside the site password. Register
    /// after <c>UseStatusCodePages…</c>.
    /// </summary>
    public static IApplicationBuilder UseBareStatusCodesForShare(this IApplicationBuilder app) =>
        app.Use((ctx, next) =>
        {
            if (IsPublicShare(ctx.Request.Path) && ctx.Features.Get<IStatusCodePagesFeature>() is { } pages)
            {
                pages.Enabled = false;
            }

            return next(ctx);
        });

    /// <summary>True for paths below <see cref="ShoppingSharePage.PathPrefix"/>.</summary>
    public static bool IsPublicShare(PathString path) =>
        path.StartsWithSegments(ShoppingSharePage.PathPrefix, StringComparison.OrdinalIgnoreCase);
}
