using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Access on a person's page in the settings: invite that person, add devices, end
/// invitations, remove passkeys or someone's access. Only for signed-in accounts; all
/// accounts of the household are equal. Every action goes back to the page it came from.
/// </summary>
internal static class AccessEndpoints
{

    /// <summary>Form value of "that's me" for a new person.</summary>
    internal const string NewPerson = "neu";

    /// <summary>Maps the routes.</summary>
    public static void MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        MapManageEndpoints(app);
        MapAgentKeyEndpoints(app);
        app.MapShareKeyEndpoints();
        InvitationWatch.Map(app);
        Household.HouseholdDeleteEndpoints.MapHouseholdDeleteEndpoints(app);

        // Invite a person from their page: the link (secret token) is shown once there, and
        // the new account becomes that person.
        _ = app.MapPost("/account/invite", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            // Sign-up limit: a full household makes no more links.
            if (!Household.HouseholdInvites.MayInviteAccount(me, store, ctx.RequestServices.GetRequiredService<Household.SignUpLimits>()))
            {
                return Results.LocalRedirect(Back(form, me));
            }

            var people = ctx.RequestServices.GetRequiredService<Profiles.ProfileStore>();
            var person = people.GetAll().FirstOrDefault(p => p.Id == form["person"].ToString());
            var name = (person?.Name ?? form["name"].ToString()).Trim();
            // The new account joins the inviter's household (ADR 0036, decision 4).
            var token = store.Invite(
                me.Id, name.Length <= PasskeyTarget.MaxNameLength ? name : null, forProfileId: person?.Id, householdId: me.HouseholdId);
            OneTimeSecret.Put(ctx, OneTimeSecret.InvitationLink, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(Back(form, me));
        });

        // Start a new household (ADR 0036 decision 7): only accounts of household one
        // (the operator household) may; whoever registers a passkey with the link becomes the
        // first account of a fresh, empty household.
        _ = app.MapPost("/account/invite-household", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me || !Household.HouseholdInvites.MayStartHousehold(me))
            {
                return Results.Forbid();
            }

            // Sign-up limits: no link beyond the household limit or the account's open links.
            if (!Household.HouseholdInvites.MayCreateStartLink(
                me, store, ctx.RequestServices.GetRequiredService<Household.HouseholdRegistry>(), ctx.RequestServices.GetRequiredService<Household.SignUpLimits>()))
            {
                return Results.LocalRedirect(Back(form, me));
            }

            var name = form["haushalt"].ToString().Trim();
            if (name.Length is 0 or > Household.HouseholdInvites.MaxNameLength)
            {
                return Results.LocalRedirect(Back(form, me));
            }

            var token = store.Invite(me.Id, newHousehold: name);
            OneTimeSecret.Put(ctx, OneTimeSecret.HouseholdLink, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(Back(form, me));
        });

        // A link for another device of my own (e.g. the iPad when the passkey is on the iPhone).
        _ = app.MapPost("/account/device-link", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var token = store.Invite(me.Id, forAccountId: me.Id);
            OneTimeSecret.Put(ctx, OneTimeSecret.InvitationLink, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(Back(form, me));
        });

        _ = app.MapPost("/account/end-invite", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            // Only an invitation of my own household (or one I made) can be ended from here.
            var id = form["id"].ToString();
            if (store.OpenInvitations().Any(i => i.Id == id && Household.HouseholdInvites.BelongsTo(i, me)))
            {
                _ = store.RemoveInvitation(id);
            }

            return Results.LocalRedirect(Back(form, me));
        });

        // Remove one of my passkeys (lost phone). The last one stays, otherwise I could not
        // sign in again. Every device signs in anew; this one stays signed in.
        _ = app.MapPost("/account/remove-passkey", async (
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

            return Results.LocalRedirect(Back(form, me));
        });
    }

    /// <summary>Maps removing accounts, extension tokens and the password switch (stage 2).</summary>
    private static void MapManageEndpoints(IEndpointRouteBuilder app)
    {
        // Remove someone else from the household; their devices are signed out within minutes
        // (the security stamp check no longer finds the account). Yourself: sign out instead.
        _ = app.MapPost("/account/remove", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            // Only an account of my own household (ADR 0036, decision 4); any other id does nothing.
            var id = form["id"].ToString();
            if (Household.HouseholdInvites.MayRemove(me, store.Find(id)))
            {
                _ = store.Delete(id);
            }

            return Results.LocalRedirect(AccountEndpoints.WithQuery(Back(form, me), "removed=1"));
        });

        // Delete your own account: passkeys, device links, extension token and the invitations you
        // created go; the household data (people, recipes, lists) stays. Never the last account,
        // or the next visitor could set the app up anew.
        _ = app.MapPost("/account/delete", async (
            IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users, SignInManager<Account> signIn) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            if (!CanDeleteSelf(store, me))
            {
                return Results.LocalRedirect(AccountEndpoints.WithQuery(Back(form, me), "error=letztes"));
            }

            _ = store.Delete(me.Id);
            await signIn.SignOutAsync().ConfigureAwait(false);
            ctx.Response.Headers["Clear-Site-Data"] = "\"cache\", \"storage\"";
            return Results.LocalRedirect(AccountEndpoints.SignInPath + "?deleted=1");
        });

        // "That's me": which person in the settings this account is (stage 3).
        _ = app.MapPost("/account/person", (
            IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users, Profiles.ProfileStore people) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            // Offered only without a person. A stale form must not move the link: the person left behind would lose their private diary.
            if (AccountEndpoints.KnownPerson(me, people) is { } current)
            {
                return Results.LocalRedirect(AccountEndpoints.MinePath(current));
            }

            // "neu": a new person with my name and nothing chosen, then straight to them; the welcome asks what they avoid.
            var id = form["profil"].ToString();
            if (id == NewPerson)
            {
                var mine = people.Save(null, me.Name, DAOlicious.Domain.IntoleranceSettings.Unrestricted).Id;
                _ = store.SetPerson(me.Id, mine);
                return Results.LocalRedirect(AccountEndpoints.WelcomePath(mine));
            }

            var person = people.GetAll().Any(p => p.Id == id) ? id : null;
            // Only a free person, as offered on the page; one taken meanwhile leads back without the notice.
            return Results.LocalRedirect(store.SetPerson(me.Id, person)
                ? AccountEndpoints.WithQuery(AccountEndpoints.MinePath(person), "person=1")
                : AccountEndpoints.SettingsPath);
        });

        // Personal token for the browser extension, shown once on the settings page.
        _ = app.MapPost("/account/token", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me || store.CreateApiToken(me.Id) is not { } token)
            {
                return Results.Forbid();
            }

            OneTimeSecret.Put(ctx, OneTimeSecret.ExtensionToken, token, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(Back(form, me));
        });

        _ = app.MapPost("/account/remove-token", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            store.RevokeApiToken(me.Id);
            return Results.LocalRedirect(Back(form, me));
        });
    }

    /// <summary>
    /// The app's agent key for automated checks (ADR 0038): any account of household one, the
    /// operator household, may create, renew or delete it (ADR 0036); accounts of an
    /// invited household may not. The key is shown once on the page the form came from.
    /// </summary>
    private static void MapAgentKeyEndpoints(IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/account/agent", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me || !Household.HouseholdInvites.IsOperator(me) || store.CreateAgentKey(me.Id) is not { } key)
            {
                return Results.Forbid();
            }

            OneTimeSecret.Put(ctx, OneTimeSecret.AgentKey, key, AccountEndpoints.SettingsPath);
            return Results.LocalRedirect(Back(form, me));
        });

        _ = app.MapPost("/account/remove-agent", (IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        {
            if (Me(ctx, store, users) is not { } me || !Household.HouseholdInvites.IsOperator(me))
            {
                return Results.Forbid();
            }

            store.RevokeAgentKey();
            return Results.LocalRedirect(Back(form, me));
        });
    }

    /// <summary>The page the form came from (hidden field <c>zurueck</c>), else your own page.</summary>
    private static string Back(IFormCollection form, Account me) =>
        AccountEndpoints.LocalPath(form["zurueck"].ToString()) ?? AccountEndpoints.MinePath(me.ProfileId);

    /// <summary>
    /// Whether <paramref name="me"/> may delete their own account: only while another account of
    /// the same household keeps access to its data (ADR 0036, decision 4).
    /// </summary>
    public static bool CanDeleteSelf(AccountStore store, Account me)
    {
        ArgumentNullException.ThrowIfNull(store);
        return store.OfHousehold(Household.HouseholdInvites.HouseholdOf(me)).Count > 1;
    }

    /// <summary>The signed-in account, or null (not signed in, or removed meanwhile).</summary>
    public static Account? Me(HttpContext ctx, AccountStore store, UserManager<Account> users) =>
        ctx.User.Identity?.IsAuthenticated == true ? store.Find(users.GetUserId(ctx.User)) : null;
}
