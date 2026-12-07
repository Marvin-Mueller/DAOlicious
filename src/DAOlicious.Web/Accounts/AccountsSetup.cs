using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DAOlicious.Web.Accounts;

/// <summary>Registers accounts with passkeys (ADR 0015) and creates <c>accounts.db</c>.</summary>
public static class AccountsSetup
{
    /// <summary>File name next to <c>recipes.db</c>.</summary>
    public const string FileName = "accounts.db";

    /// <summary>
    /// Identity with passkeys, a long-lived sign-in cookie and the invitation service.
    /// Removing an account ends its sessions within <see cref="SessionCheck"/>.
    /// </summary>
    public static IServiceCollection AddAccounts(this IServiceCollection services, string accountsDbPath)
    {
        _ = services.AddDbContext<AccountsDbContext>(o => o.UseSqlite($"Data Source={accountsDbPath}"));
        _ = services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        _ = services.AddIdentityCore<IdentityUser>(o =>
            {
                o.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
                o.User.RequireUniqueEmail = false;
                o.User.AllowedUserNameCharacters = string.Empty; // any name, checked by AccountNames
            })
            .AddEntityFrameworkStores<AccountsDbContext>()
            .AddSignInManager();
        _ = services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "dao-session";
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromDays(90);
            o.SlidingExpiration = true;
            o.LoginPath = "/anmelden";
        });
        _ = services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = SessionCheck);
        _ = services.AddScoped<InvitationService>();
        return services;
    }

    /// <summary>How often a signed-in session is checked against the store.</summary>
    public static readonly TimeSpan SessionCheck = TimeSpan.FromMinutes(1);

    private static readonly Lock CreateLock = new();

    /// <summary>
    /// Creates <c>accounts.db</c> with its tables when it does not exist yet. Serialized, because
    /// several app instances in one process (tests) may share the file and race on the schema.
    /// </summary>
    public static void EnsureAccountsStore(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        lock (CreateLock)
        {
            _ = db.Database.EnsureCreated();
        }
    }
}
