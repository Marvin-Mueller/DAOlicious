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
    public const string SignInPath = "/anmelden";

    /// <summary>Asks the browser for the site password (Basic auth) while it is still allowed.</summary>
    public const string PasswordSignInPath = "/anmelden-mit-passwort";

    /// <summary>Invitation links: <c>/einladung/&lt;token&gt;</c>.</summary>
    public const string InvitationPath = "/einladung";

    /// <summary>Where the access settings live.</summary>
    public const string SettingsPath = "/profile";

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/konto/anmelden/optionen", async (SignInManager<Account> signIn) =>
            Results.Content(await signIn.MakePasskeyRequestOptionsAsync(user: null).ConfigureAwait(false), "application/json"))
            .AllowAnonymous().DisableAntiforgery();

        _ = app.MapPost("/konto/anmelden", async (
            IFormCollection form, SignInManager<Account> signIn, UserManager<Account> users) =>
        {
            var back = LocalPath(form["zurueck"]) ?? "/";
            var credential = form["credential"].ToString();
            if (string.IsNullOrEmpty(credential))
            {
                return Results.LocalRedirect(SignInPath + "?fehler=1");
            }

            var result = await signIn.PerformPasskeyAssertionAsync(credential).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return Results.LocalRedirect(SignInPath + "?fehler=1");
            }

            // Like SignInManager.PasskeySignInAsync, but persistent: the app stays signed in.
            _ = await users.AddOrUpdatePasskeyAsync(result.User, result.Passkey).ConfigureAwait(false);
            await signIn.SignInAsync(result.User, isPersistent: true).ConfigureAwait(false);
            return Results.LocalRedirect(back);
        }).AllowAnonymous();

        _ = app.MapPost("/konto/abmelden", async (IFormCollection _, SignInManager<Account> signIn) =>
        {
            await signIn.SignOutAsync().ConfigureAwait(false);
            return Results.LocalRedirect(SignInPath);
        }).AllowAnonymous();

        // Antiforgery stays on: js/passkey.js sends the whole form, token included.
        _ = app.MapPost("/konto/passkey/optionen", async (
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

        _ = app.MapPost("/konto/passkey/speichern", SavePasskeyAsync).AllowAnonymous();

        app.MapAccessEndpoints();
        return app;
    }

    /// <summary>
    /// Path for a redirect after an action, only when it stays on this site
    /// (<c>/x</c>, not <c>//evil</c> or <c>/\evil</c>).
    /// </summary>
    public static string? LocalPath(string? value) =>
        value is { Length: > 0 } v && v[0] == '/' && (v.Length == 1 || (v[1] != '/' && v[1] != '\\'))
            ? v
            : null;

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
    /// A new account whose name matches a person in the settings who has no account yet
    /// becomes that person ("Robin" → Robin), so "Today for" starts right. Changeable later.
    /// </summary>
    private static void LinkPersonByName(AccountStore store, Profiles.ProfileStore people, Account account)
    {
        var taken = store.All().Select(a => a.ProfileId).OfType<string>().ToHashSet(StringComparer.Ordinal);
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
        var failed = Results.LocalRedirect(back + (back.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "fehler=passkey");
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
        Account? account;
        if (target.IsNew)
        {
            if (store.Find(entity.Id) is not null)
            {
                return failed;
            }

            account = new Account
            {
                Id = entity.Id,
                Name = entity.Name,
                CreatedAt = DateTimeOffset.UtcNow,
            };
            var created = await signIn.UserManager.CreateAsync(account).ConfigureAwait(false);
            if (!created.Succeeded)
            {
                return failed;
            }
        }
        else
        {
            account = entity.Id == target.AccountId ? await signIn.UserManager.FindByIdAsync(entity.Id).ConfigureAwait(false) : null;
            if (account is null)
            {
                return failed;
            }
        }

        var passkey = attestation.Passkey;
        passkey.Name = DeviceName.From(ctx.Request.Headers.UserAgent.ToString());
        var added = await signIn.UserManager.AddOrUpdatePasskeyAsync(account, passkey).ConfigureAwait(false);
        if (!added.Succeeded)
        {
            return failed;
        }

        if (target.Invitation is { } used)
        {
            _ = store.RemoveInvitation(used.Id);
        }

        if (target.IsNew)
        {
            LinkPersonByName(store, people, account);
        }

        await signIn.SignInAsync(account, isPersistent: true).ConfigureAwait(false);
        return Results.LocalRedirect(target.IsNew || target.Invitation is not null ? "/" : SettingsPath + "?passkey=neu#zugang");
    }
}

/// <summary>
/// For whom a new passkey is created: a new person with an invitation, a device for an
/// existing account (device link or signed in), or the very first account (only behind
/// the site password). Anything else gets no passkey.
/// </summary>
/// <param name="AccountId">Existing account id, or a fresh one for a new account.</param>
/// <param name="Name">Account name (for a new account from the form).</param>
/// <param name="IsNew">Whether a new account is created.</param>
/// <param name="Invitation">The invitation used, consumed once the passkey is saved.</param>
internal sealed record PasskeyTarget(string AccountId, string Name, bool IsNew, Invitation? Invitation)
{
    /// <summary>Longest account name.</summary>
    public const int MaxNameLength = 40;

    /// <summary>Resolves the target from the form and who is asking, or null when not allowed.</summary>
    public static PasskeyTarget? Resolve(
        HttpContext ctx, IFormCollection form, AccountStore store, UserManager<Account> users, SitePasswordOptions site)
    {
        var token = form["einladung"].ToString();
        if (token.Length > 0)
        {
            return store.FindInvitation(token) is { } invitation ? FromInvitation(form, store, invitation) : null;
        }

        if (ctx.User.Identity?.IsAuthenticated == true)
        {
            return store.Find(users.GetUserId(ctx.User)) is { } me ? new(me.Id, me.Name, IsNew: false, null) : null;
        }

        // First account: whoever can open the site today (site password) sets it up.
        var behindPassword = !SiteCredentials.IsEnabled(site)
            || SiteCredentials.Matches(ctx.Request.Headers.Authorization.ToString(), site);
        return store.IsEmpty && behindPassword ? NewAccount(form, null) : null;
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
