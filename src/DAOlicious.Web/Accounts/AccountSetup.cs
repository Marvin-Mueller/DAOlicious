using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Accounts;

/// <summary>Registers accounts with passkeys (ADR 0015): Identity core, cookie sign-in, the JSON store.</summary>
public static class AccountSetup
{
    /// <summary>Signed in for half a year; every visit extends it ("stay signed in").</summary>
    public static readonly TimeSpan SignInLifetime = TimeSpan.FromDays(180);

    /// <summary>Name of the sign-in cookie.</summary>
    public const string CookieName = "dao-auth";

    /// <summary>
    /// Adds the account services; <paramref name="filePath"/> is <c>accounts.json</c>,
    /// <paramref name="gate"/> the household's lock (ADR 0027).
    /// </summary>
    public static IServiceCollection AddAccounts(this IServiceCollection services, string filePath, bool isDevelopment, Lock? gate = null)
    {
        _ = services.AddSingleton<InvitationWatch>();
        _ = services.AddSingleton(sp => new AccountStore(filePath, sp.GetRequiredService<TimeProvider>(), gate));

        _ = services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        _ = services.AddAuthorization();
        _ = services.AddIdentityCore<Account>(o =>
            {
                // Names are display names ("Anna-Lena", "Jürg"), not logins: any character.
                o.User.AllowedUserNameCharacters = string.Empty;
                o.SignIn.RequireConfirmedAccount = false;
            })
            .AddUserStore<AccountUserStore>()
            .AddSignInManager();

        _ = services.Configure<IdentityPasskeyOptions>(o =>
        {
            // Discoverable passkeys: sign in with one tap, no user name to type.
            o.ResidentKeyRequirement = "required";
            // Face ID, fingerprint or device PIN every time: the passkey is the second factor.
            o.UserVerificationRequirement = "required";
        });

        _ = services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = CookieName;
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = isDevelopment ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = SignInLifetime;
            o.SlidingExpiration = true;
            o.LoginPath = AccountEndpoints.SignInPath;
            // Pages and API answer for themselves (SitePasswordMiddleware); never redirect an API call.
            o.Events.OnRedirectToLogin = ctx => Deny(ctx, StatusCodes.Status401Unauthorized);
            o.Events.OnRedirectToAccessDenied = ctx => Deny(ctx, StatusCodes.Status403Forbidden);
        });

        // A removed passkey or account ends sign-ins on other devices within minutes.
        _ = services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));
        return services;
    }

    private static Task Deny(RedirectContext<CookieAuthenticationOptions> ctx, int status)
    {
        ctx.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}
