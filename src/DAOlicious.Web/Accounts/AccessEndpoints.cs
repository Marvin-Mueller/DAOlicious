using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Settings → "Zugang" (access): invite people, add devices, end invitations and remove
/// passkeys. Only for signed-in accounts; all accounts of the household are equal.
/// </summary>
internal static class AccessEndpoints
{
    private const string Section = "#zugang";

    /// <summary>Maps the routes.</summary>
    public static void MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        // Invite a person: the link (secret token) is shown once on the settings page.
        _ = app.MapPost("/konto/einladen", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var name = form["name"].ToString().Trim();
            var token = store.Invite(me.Id, name.Length <= PasskeyTarget.MaxNameLength ? name : null);
            return Results.LocalRedirect($"{AccountEndpoints.SettingsPath}?einladung={token}{Section}");
        });

        // A link for another device of my own (e.g. the iPad when the passkey is on the iPhone).
        _ = app.MapPost("/konto/geraet-link", (IFormCollection _, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var token = store.Invite(me.Id, forAccountId: me.Id);
            return Results.LocalRedirect($"{AccountEndpoints.SettingsPath}?einladung={token}{Section}");
        });

        _ = app.MapPost("/konto/einladung-beenden", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is null)
            {
                return Results.Forbid();
            }

            _ = store.RemoveInvitation(form["id"].ToString());
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });

        // Remove one of my passkeys (lost phone). The last one stays, otherwise I could not
        // sign in again. Every device signs in anew; this one stays signed in.
        _ = app.MapPost("/konto/passkey-entfernen", async (
            IFormCollection form, HttpContext ctx, AccountStore store, SignInManager<Account> signIn) =>
        {
            if (Me(ctx, store, signIn.UserManager) is not { } me)
            {
                return Results.Forbid();
            }

            var id = form["id"].ToString();
            if (me.Passkeys.Count > 1 && me.Passkeys.Any(p => p.CredentialId == id))
            {
                _ = await signIn.UserManager.RemovePasskeyAsync(me, AccountStore.DecodeId(id)).ConfigureAwait(false);
                _ = await signIn.UserManager.UpdateSecurityStampAsync(me).ConfigureAwait(false);
                await signIn.RefreshSignInAsync(me).ConfigureAwait(false);
            }

            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });
    }

    /// <summary>The signed-in account, or null (site password only, or removed meanwhile).</summary>
    public static Account? Me(HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        ctx.User.Identity?.IsAuthenticated == true ? store.Find(users.GetUserId(ctx.User)) : null;
}
