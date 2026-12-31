using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Signing in and out with passkeys and creating passkeys (ADR 0015). The browser asks for
/// options with <c>fetch</c>, runs WebAuthn (<c>js/passkey.js</c>) and then submits the form
/// with the credential, so the final step is an antiforgery-checked form post like every
/// other action in the app.
/// </summary>
public static class AccountEndpoints
{
    /// <summary>The sign-in page.</summary>
    public const string SignInPath = "/sign-in";

    /// <summary>Invitation links: <c>/invite/&lt;token&gt;</c>.</summary>
    public const string InvitationPath = "/invite";

    /// <summary>Where the access settings live.</summary>
    public const string SettingsPath = "/profile";

    /// <summary>
    /// Former page "Zugang". Access now lives with each person (their page in the settings);
    /// this address forwards to your own person, so old links and bookmarks keep working.
    /// </summary>
    public const string AccessPath = SettingsPath + "/access";

    /// <summary>Your own page in the settings: your person, or the overview while you have none.</summary>
    public static string MinePath(string? profileId) =>
        profileId is null ? SettingsPath : $"{SettingsPath}/person/{Uri.EscapeDataString(profileId)}";

    /// <summary>The account's person if it still exists; null without one or after it was deleted.</summary>
    internal static string? KnownPerson(Account? account, Profiles.ProfileStore people) =>
        account?.ProfileId is { } id && people.GetAll().Any(p => p.Id == id) ? id : null;

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/account/sign-in/options", async (SignInManager<Account> signIn) =>
            Results.Content(await signIn.MakePasskeyRequestOptionsAsync(user: null).ConfigureAwait(false), "application/json"))
            .AllowAnonymous().DisableAntiforgery();

        _ = app.MapPost("/account/sign-in", async (
            IFormCollection form, SignInManager<Account> signIn, UserManager<Account> users) =>
        {
            var back = LocalPath(form["zurueck"]) ?? "/";
            var failed = Results.LocalRedirect(back == "/"
                ? SignInPath + "?error=1"
                : $"{SignInPath}?error=1&back={Uri.EscapeDataString(back)}");
            var credential = form["credential"].ToString();
            if (string.IsNullOrEmpty(credential))
            {
                return failed;
            }

            var result = await signIn.PerformPasskeyAssertionAsync(credential).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return failed;
            }

            // Like SignInManager.PasskeySignInAsync, but persistent: the app stays signed in.
            _ = await users.AddOrUpdatePasskeyAsync(result.User, result.Passkey).ConfigureAwait(false);
            await signIn.SignInAsync(result.User, isPersistent: true).ConfigureAwait(false);
            return Results.LocalRedirect(back);
        }).AllowAnonymous();

        _ = app.MapPost("/account/sign-out", async (IFormCollection _, HttpContext ctx, SignInManager<Account> signIn) =>
        {
            await signIn.SignOutAsync().ConfigureAwait(false);
            // A shared device keeps no household pages in the offline cache (ADR 0017).
            ctx.Response.Headers["Clear-Site-Data"] = "\"cache\", \"storage\"";
            return Results.LocalRedirect(SignInPath);
        }).AllowAnonymous();

        // Antiforgery stays on: js/passkey.js sends the whole form, token included.
        _ = app.MapPost("/account/passkey/options", async (
            IFormCollection form, HttpContext ctx, AccountStore store, SignInManager<Account> signIn, IOptions<SitePasswordOptions> site) =>
        {
            if (PasskeyTarget.Resolve(ctx, form, store, signIn.UserManager, site.Value) is not { } target)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var json = await signIn.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
            {
                Id = target.AccountId,
                Name = target.Name,
                DisplayName = target.Name,
            }).ConfigureAwait(false);
            return Results.Content(json, "application/json");
        }).AllowAnonymous();

        _ = app.MapPost("/account/passkey/save", SavePasskeyAsync).AllowAnonymous();

        _ = app.MapGet(AccessPath, (HttpContext ctx, AccountStore store, UserManager<Account> users, Profiles.ProfileStore people) =>
            Results.LocalRedirect(MinePath(KnownPerson(AccessEndpoints.Me(ctx, store, users), people))));

        app.MapAccessEndpoints();
        return app;
    }

    /// <summary>
    /// Path for a redirect after an action, only when it stays on this site
    /// (<c>/x</c>, not <c>//evil</c>, <c>/\evil</c> or <c>/\t/evil</c>: browsers drop tabs and
    /// line breaks from addresses and read a backslash like a slash).
    /// </summary>
    public static string? LocalPath(string? value) =>
        value is { Length: > 0 } v && v[0] == '/' && (v.Length == 1 || v[1] != '/')
        && !v.Any(c => c == '\\' || char.IsControl(c) || char.IsWhiteSpace(c))
            ? v
            : null;

    /// <summary>Adds <paramref name="query"/> (<c>key=value</c>) to a local path, before any <c>#fragment</c>.</summary>
    public static string WithQuery(string path, string query)
    {
        ArgumentNullException.ThrowIfNull(path);
        var hash = path.IndexOf('#', StringComparison.Ordinal);
        var (head, fragment) = hash < 0 ? (path, string.Empty) : (path[..hash], path[hash..]);
        return head + (head.Contains('?', StringComparison.Ordinal) ? "&" : "?") + query + fragment;
    }

    /// <summary>
    /// The site's address as the browser sees it. Fly.io ends TLS at its edge and forwards
    /// plain HTTP with <c>X-Forwarded-Proto</c>; links shown to people must say https.
    /// </summary>
    public static string Origin(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scheme = request.Headers["X-Forwarded-Proto"].ToString() is "https" ? "https" : request.Scheme;
        return $"{scheme}://{request.Host}";
    }

    /// <summary>
    /// Invited from a person's page: the new account becomes that person, unless the person
    /// is gone or has an account meanwhile. False when nothing was linked.
    /// </summary>
    private static bool LinkInvitedPerson(AccountStore store, Profiles.ProfileStore people, Account account, Invitation? invitation)
    {
        if (invitation?.ForProfileId is not { } id
            || people.GetAll().All(p => p.Id != id)
            || store.OfHousehold(Household.HouseholdInvites.HouseholdOf(account)).Any(a => a.Id != account.Id && a.ProfileId == id))
        {
            return false;
        }

        store.SetPerson(account.Id, id);
        return true;
    }

    /// <summary>
    /// A new account whose name matches a person in the settings who has no account yet
    /// becomes that person ("Robin" → Robin), so "Today for" starts right. Changeable later.
    /// </summary>
    private static void LinkPersonByName(AccountStore store, Profiles.ProfileStore people, Account account)
    {
        var taken = store.OfHousehold(Household.HouseholdInvites.HouseholdOf(account)).Select(a => a.ProfileId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var match = people.GetAll().Where(p => !taken.Contains(p.Id)
            && string.Equals(p.Name.Trim(), account.Name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (match.Count == 1)
        {
            store.SetPerson(account.Id, match[0].Id);
        }
    }

    private static async Task<IResult> SavePasskeyAsync(
        HttpContext ctx, IFormCollection form, AccountStore store, SignInManager<Account> signIn, IOptions<SitePasswordOptions> site,
        Profiles.ProfileStore people)
    {
        var back = LocalPath(form["zurueck"]) ?? SettingsPath;
        var failed = Results.LocalRedirect(WithQuery(back, "error=passkey"));
        var credential = form["credential"].ToString();
        if (string.IsNullOrEmpty(credential)
            || PasskeyTarget.Resolve(ctx, form, store, signIn.UserManager, site.Value) is not { } target)
        {
            return failed;
        }

        var attestation = await signIn.PerformPasskeyAttestationAsync(credential).ConfigureAwait(false);
        if (!attestation.Succeeded)
        {
            return failed;
        }

        // The account comes from the options step (kept by Identity), never from this form.
        var entity = attestation.UserEntity;
        if (!target.IsNew && entity.Id != target.AccountId)
        {
            return failed;
        }

        // An invitation lets in exactly one passkey: taken before anything is saved.
        if (target.Invitation is { } used && !store.RemoveInvitation(used.Id))
        {
            return failed;
        }

        // A new account joins the invitation's household, or a fresh one for a link that
        // starts a household; its people are that household's, not the request's.
        var household = target.IsNew ? Household.HouseholdInvites.Join(
            target.Invitation, ctx.RequestServices.GetRequiredService<Household.HouseholdRegistry>(), ctx.RequestServices.GetRequiredService<Household.SignUpLimits>()) : null;
        if (target.IsNew && household is null)
        {
            if (target.Invitation is { } kept)
            {
                store.RestoreInvitation(kept);
            }

            return failed;
        }

        var passkey = attestation.Passkey;
        passkey.Name = DeviceName.From(ctx.Request.Headers.UserAgent.ToString());
        if (await SaveAsync(target, entity, passkey, signIn.UserManager, household?.Id).ConfigureAwait(false) is not { } account)
        {
            // Not saved (e.g. the account changed at the same moment): the link stays usable.
            if (target.Invitation is { } unused)
            {
                store.RestoreInvitation(unused);
            }

            return failed;
        }

        if (target.Invitation is { } taken)
        {
            ctx.RequestServices.GetRequiredService<InvitationWatch>().Add(taken);
        }

        if (household is not null && !LinkInvitedPerson(store, household.People, account, target.Invitation))
        {
            LinkPersonByName(store, household.People, account);
        }

        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        if (!target.IsNew && target.Invitation is null)
        {
            return Results.LocalRedirect(WithQuery(MinePath(KnownPerson(store.Find(account.Id), people)), "passkey=neu"));
        }

        // A new person goes straight to their own settings (intolerances, diet), or picks who they are.
        return Results.LocalRedirect(target.IsNew ? WelcomePath(store.Find(account.Id)?.ProfileId) : "/");
    }

    /// <summary>Settings page for a new account: their own person, or the "that's me" choice.</summary>
    internal static string WelcomePath(string? profileId) =>
        WithQuery(MinePath(profileId), "welcome=1");

    private static async Task<Account?> SaveAsync(
        PasskeyTarget target, PasskeyUserEntity entity, UserPasskeyInfo passkey, UserManager<Account> users, string? householdId)
    {
        Account? account;
        if (target.IsNew)
        {
            // Created together with its passkey: there is never an account nobody can sign in to.
            account = new Account
            {
                Id = entity.Id,
                Name = entity.Name,
                CreatedAt = DateTimeOffset.UtcNow,
                Passkeys = [AccountUserStore.ToStored(passkey)],
                OnlyAsFirst = target.Invitation is null,
                HouseholdId = householdId is Household.HouseholdRegistry.HomeId ? null : householdId,
            };
            return (await users.CreateAsync(account).ConfigureAwait(false)).Succeeded ? account : null;
        }

        account = await users.FindByIdAsync(entity.Id).ConfigureAwait(false);
        return account is not null && (await users.AddOrUpdatePasskeyAsync(account, passkey).ConfigureAwait(false)).Succeeded
            ? account
            : null;
    }
}

/// <summary>
/// For whom a new passkey is created: a new person with an invitation, a device for an
/// existing account (device link or signed in), or the very first account (only in local
/// development). Anything else gets no passkey.
/// </summary>
/// <param name="AccountId">Existing account id, or a fresh one for a new account.</param>
/// <param name="Name">Account name (for a new account from the form).</param>
/// <param name="IsNew">Whether a new account is created.</param>
/// <param name="Invitation">The invitation used, consumed right before the passkey is saved.</param>
internal sealed record PasskeyTarget(string AccountId, string Name, bool IsNew, Invitation? Invitation)
{
    /// <summary>Longest account name.</summary>
    public const int MaxNameLength = 40;

    /// <summary>Resolves the target from the form and who is asking, or null when not allowed.</summary>
    public static PasskeyTarget? Resolve(
        HttpContext ctx, IFormCollection form, AccountStore store, UserManager<Account> users, SitePasswordOptions site)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(site);
        var token = form["einladung"].ToString();
        if (token.Length > 0)
        {
            return store.FindInvitation(token) is { } invitation ? FromInvitation(form, store, invitation) : null;
        }

        if (ctx.User.Identity?.IsAuthenticated == true)
        {
            return store.Find(users.GetUserId(ctx.User)) is { } me ? new(me.Id, me.Name, IsNew: false, null) : null;
        }

        // First account: in local development from the settings; on the hosted instance the
        // machine command `invite` prints its link (docs/automation/operations.md).
        return store.IsEmpty && site.IsDevelopment ? NewAccount(form, null) : null;
    }

    private static PasskeyTarget? FromInvitation(IFormCollection form, AccountStore store, Invitation invitation)
    {
        if (invitation.ForAccountId is not { } id)
        {
            return NewAccount(form, invitation);
        }

        // A device link: the passkey goes to that account (gone if it was removed meanwhile).
        return store.Find(id) is { } owner ? new(owner.Id, owner.Name, IsNew: false, invitation) : null;
    }

    private static PasskeyTarget? NewAccount(IFormCollection form, Invitation? invitation)
    {
        var name = form["name"].ToString().Trim();
        return name.Length is > 0 and <= MaxNameLength
            ? new(Guid.NewGuid().ToString("N"), name, IsNew: true, invitation)
            : null;
    }
}
