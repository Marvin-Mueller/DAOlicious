using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Sign-in with passkeys, invitations and account management (ADR 0015). Plain form posts
/// (antiforgery via <c>UseAntiforgery()</c>); the passkey ceremonies fetch their options as
/// JSON from <c>js/passkeys.js</c>.
/// </summary>
public static class AccountEndpoints
{
    /// <summary>Where the settings page shows the access section.</summary>
    public const string SettingsAnchor = "/profile#zugang";

    /// <summary>Maps the account routes.</summary>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/konto");
        // Every post here comes from a page form or js/passkeys.js with the page's token.
        // Endpoints without a form parameter would not reject a missing token on their own.
        _ = group.WithMetadata(new RequireAntiforgeryTokenAttribute());
        _ = group.AddEndpointFilter(async (context, next) =>
            context.HttpContext.Features.Get<IAntiforgeryValidationFeature>() is { IsValid: false }
                ? Results.BadRequest()
                : await next(context).ConfigureAwait(false));

        // --- sign in (reachable without the site password) --------------------------------
        _ = group.MapPost("/anmelden/optionen", async (SignInManager<IdentityUser> signIn) =>
            Results.Content(await signIn.MakePasskeyRequestOptionsAsync(null).ConfigureAwait(false), "application/json"));

        _ = group.MapPost("/anmelden", async (IFormCollection form, SignInManager<IdentityUser> signIn,
            UserManager<IdentityUser> users) =>
        {
            var credential = form["credential"].ToString();
            if (string.IsNullOrEmpty(credential))
            {
                return Results.LocalRedirect("/anmelden?fehler=1");
            }

            // Like PasskeySignInAsync, but persistent ("stay signed in"): the app lives on the phone.
            var assertion = await signIn.PerformPasskeyAssertionAsync(credential).ConfigureAwait(false);
            if (!assertion.Succeeded || !await signIn.CanSignInAsync(assertion.User).ConfigureAwait(false))
            {
                return Results.LocalRedirect("/anmelden?fehler=1");
            }

            _ = await users.AddOrUpdatePasskeyAsync(assertion.User, assertion.Passkey).ConfigureAwait(false);
            await signIn.SignInAsync(assertion.User, isPersistent: true, authenticationMethod: "passkey").ConfigureAwait(false);
            return Results.LocalRedirect("/");
        });

        // --- invitation: create the account with a passkey --------------------------------
        _ = group.MapPost("/einladung/{token}/optionen", async (string token, IFormCollection form,
            InvitationService invitations, SignInManager<IdentityUser> signIn) =>
        {
            var name = AccountNames.Clean(form["name"]);
            if (name is null || await invitations.FindOpenAsync(token).ConfigureAwait(false) is null)
            {
                return Results.BadRequest();
            }

            var entity = new PasskeyUserEntity { Id = Guid.NewGuid().ToString(), Name = name, DisplayName = name };
            return Results.Content(await signIn.MakePasskeyCreationOptionsAsync(entity).ConfigureAwait(false), "application/json");
        });

        _ = group.MapPost("/einladung/{token}", async (string token, IFormCollection form,
            InvitationService invitations, SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users,
            ILoggerFactory logs) =>
        {
            var back = $"/einladung/{Uri.EscapeDataString(token)}";
            if (await invitations.FindOpenAsync(token).ConfigureAwait(false) is null)
            {
                return Results.LocalRedirect(back);
            }

            var attestation = await signIn.PerformPasskeyAttestationAsync(form["credential"].ToString()).ConfigureAwait(false);
            if (!attestation.Succeeded)
            {
                AccountLog.PasskeyFailed(logs.CreateLogger(nameof(AccountEndpoints)), attestation.Failure?.Message);
                return Results.LocalRedirect(back + "?fehler=passkey");
            }

            var user = new IdentityUser { Id = attestation.UserEntity.Id, UserName = attestation.UserEntity.Name };
            var created = await users.CreateAsync(user).ConfigureAwait(false);
            if (!created.Succeeded)
            {
                return Results.LocalRedirect(back + "?fehler=name");
            }

            _ = await users.AddOrUpdatePasskeyAsync(user, attestation.Passkey).ConfigureAwait(false);
            _ = await invitations.RedeemAsync(token).ConfigureAwait(false);
            await signIn.SignInAsync(user, isPersistent: true).ConfigureAwait(false);
            return Results.LocalRedirect("/?willkommen=1");
        });

        // --- managing access (behind the gate) --------------------------------------------
        _ = group.MapPost("/einladungen", async (HttpContext context, InvitationService invitations) =>
        {
            var token = await invitations.CreateAsync(CreatorName(context.User)).ConfigureAwait(false);
            return Results.LocalRedirect($"/profile?einladung={token}#zugang");
        });

        _ = group.MapPost("/einladungen/{id:int}/zurueckziehen", async (int id, InvitationService invitations) =>
        {
            await invitations.RevokeAsync(id).ConfigureAwait(false);
            return Results.LocalRedirect(SettingsAnchor);
        });

        _ = group.MapPost("/{userId}/entfernen", async (string userId, UserManager<IdentityUser> users) =>
        {
            if (await users.FindByIdAsync(userId).ConfigureAwait(false) is { } user)
            {
                _ = await users.DeleteAsync(user).ConfigureAwait(false);
            }

            return Results.LocalRedirect(SettingsAnchor);
        });

        _ = group.MapPost("/abmelden", async (SignInManager<IdentityUser> signIn) =>
        {
            await signIn.SignOutAsync().ConfigureAwait(false);
            return Results.LocalRedirect("/anmelden?abgemeldet=1");
        });

        return app;
    }

    /// <summary>Paths that must work without the site password: signing in and invitations.</summary>
    public static bool IsPublic(PathString path) =>
        path.Equals("/anmelden", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/einladung", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/konto/anmelden", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/konto/einladung", StringComparison.OrdinalIgnoreCase);

    private static string CreatorName(ClaimsPrincipal user) =>
        user.Identity is { IsAuthenticated: true, Name: { } name } ? name : string.Empty;
}

internal static partial class AccountLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey creation failed: {Reason}")]
    public static partial void PasskeyFailed(ILogger logger, string? reason);
}
