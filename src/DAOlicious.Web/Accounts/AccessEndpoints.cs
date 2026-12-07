using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Settings → "Zugang" (access): invite people, add devices, end invitations and remove
/// passkeys. Only for signed-in accounts; all accounts of the household are equal.
/// </summary>
internal static class AccessEndpoints
{
    private const string Section = "#zugang";

    /// <summary>Form value of "that's me" for a new person.</summary>
    internal const string NewPerson = "neu";

    /// <summary>Maps the routes.</summary>
    public static void MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        MapManageEndpoints(app);

        // Invite a person: the link (secret token) is shown once on the settings page.
        _ = app.MapPost("/konto/einladen", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var name = form["name"].ToString().Trim();
            var token = store.Invite(me.Id, name.Length <= PasskeyTarget.MaxNameLength ? name : null);
            OneTimeSecret.Put(ctx, OneTimeSecret.InvitationLink, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });

        // A link for another device of my own (e.g. the iPad when the passkey is on the iPhone).
        _ = app.MapPost("/konto/geraet-link", (IFormCollection _, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var token = store.Invite(me.Id, forAccountId: me.Id);
            OneTimeSecret.Put(ctx, OneTimeSecret.InvitationLink, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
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

    /// <summary>Maps removing accounts, extension tokens and the password switch (stage 2).</summary>
    private static void MapManageEndpoints(IEndpointRouteBuilder app)
    {
        // Remove someone else from the household; their devices are signed out within minutes
        // (the security stamp check no longer finds the account). Yourself: sign out instead.
        _ = app.MapPost("/konto/entfernen", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var id = form["id"].ToString();
            if (id != me.Id)
            {
                _ = store.Delete(id);
            }

            return Results.LocalRedirect(AccountEndpoints.SettingsPath + "?entfernt=1" + Section);
        });

        // "That's me": which person in the settings this account is (stage 3).
        _ = app.MapPost("/konto/person", (
            IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users, Profiles.ProfileStore people) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            // "neu": a new person with my name and default settings, then straight to them.
            var id = form["profil"].ToString();
            if (id == NewPerson)
            {
                id = people.Save(null, me.Name, DAOlicious.Domain.IntoleranceSettings.Default).Id;
            }

            var person = people.GetAll().Any(p => p.Id == id) ? id : null;
            store.SetPerson(me.Id, person);
            return Results.LocalRedirect(person is null
                ? AccountEndpoints.SettingsPath + "?person=1" + Section
                : $"{AccountEndpoints.SettingsPath}?person=1#person-{person}");
        });

        // Personal token for the browser extension, shown once on the settings page.
        _ = app.MapPost("/konto/token", (IFormCollection _, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me || store.CreateApiToken(me.Id) is not { } token)
            {
                return Results.Forbid();
            }

            OneTimeSecret.Put(ctx, OneTimeSecret.ExtensionToken, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });

        _ = app.MapPost("/konto/token-entfernen", (IFormCollection _, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            store.RevokeApiToken(me.Id);
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });

        // The shared password: off once everyone has a passkey; on again if needed.
        _ = app.MapPost("/konto/passwort", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { Passkeys.Count: > 0 })
            {
                return Results.Forbid();
            }

            store.SetPasswordSignIn(form["an"] == "1");
            return Results.LocalRedirect(AccountEndpoints.SettingsPath + Section);
        });
    }

    /// <summary>The signed-in account, or null (site password only, or removed meanwhile).</summary>
    public static Account? Me(HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        ctx.User.Identity?.IsAuthenticated == true ? store.Find(users.GetUserId(ctx.User)) : null;
}
