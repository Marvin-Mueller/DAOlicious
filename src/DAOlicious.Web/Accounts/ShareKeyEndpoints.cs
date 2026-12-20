using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Create, renew and delete your own share key for the iPhone image Shortcut (ADR 0081), from
/// your person page or the share setup page. The key is shown once on the page the form came from.
/// </summary>
internal static class ShareKeyEndpoints
{
    /// <summary>Where the share setup page lives; a key made there is shown there.</summary>
    internal const string GuidePath = "/guide";

    /// <summary>Maps the routes (antiforgery checked by the form binding).</summary>
    public static void MapShareKeyEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/account/share-key", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (AccessEndpoints.Me(ctx, store, users) is not { } me || store.CreateShareKey(me.Id) is not { } key)
            {
                return Results.Forbid();
            }

            var back = Back(form, me);
            OneTimeSecret.Put(ctx, OneTimeSecret.ShareKey, key, SecretPath(back));
            return Results.LocalRedirect(back);
        });

        _ = app.MapPost("/account/remove-share-key", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (AccessEndpoints.Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            store.RevokeShareKey(me.Id);
            return Results.LocalRedirect(Back(form, me));
        });
    }

    /// <summary>The cookie path the new key waits under: the share setup page or the settings.</summary>
    internal static string SecretPath(string back) =>
        back.StartsWith(GuidePath + "/", StringComparison.OrdinalIgnoreCase) ? GuidePath : AccountEndpoints.SettingsPath;

    private static string Back(IFormCollection form, Account me) =>
        AccountEndpoints.LocalPath(form["zurueck"].ToString()) ?? AccountEndpoints.MinePath(me.ProfileId);
}
