using DAOlicious.Web.Api;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.DataProtection;

namespace DAOlicious.Web.Security;

/// <summary>
/// The access gate of the hosted instance: passkey sign-in (ADR 0015), the site password (HTTP
/// Basic auth) and the API token. Without <c>Daolicious:Auth:Password</c> (local dev) it lets
/// everything through.
/// </summary>
public static class AccessSetup
{
    /// <summary>Adds the API token and site password options, the login brake and the form keys.</summary>
    public static IServiceCollection AddAccessGate(this IServiceCollection services, IConfiguration configuration, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // Set the token via User Secrets or appsettings.Development.json; never commit a real value.
        _ = services.Configure<ApiTokenOptions>(configuration.GetSection("Daolicious:Api"));
        // The Verdict API also accepts the site password (Basic auth), so the browser
        // extension can talk to the hosted instance without a second secret.
        _ = services.Configure<SitePasswordOptions>(configuration.GetSection("Daolicious:Auth"))
            .PostConfigure<SitePasswordOptions>(o => o.IsDevelopment = isDevelopment);
        // Brakes password guessing on the site gate and the Verdict API (429 after repeated failures).
        _ = services.AddSingleton<LoginThrottle>();

        // Antiforgery keys on the data volume, so forms keep working after the machine restarts.
        var keysPath = configuration["Daolicious:DataProtectionKeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            _ = services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        return services;
    }

    /// <summary>Adds sign-in, the household check, agent access and the site password to the pipeline.</summary>
    public static WebApplication UseAccessGate(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        _ = app.UseAuthentication();
        _ = app.UseMiddleware<UnknownHouseholdMiddleware>();
        var sitePassword = new SitePasswordOptions();
        app.Configuration.GetSection("Daolicious:Auth").Bind(sitePassword);
        sitePassword.IsDevelopment = app.Environment.IsDevelopment();
        // Automated checks from the cloud with the household's agent key (ADR 0038), read-only.
        _ = app.UseMiddleware<AgentAccessMiddleware>();
        _ = app.UseMiddleware<SitePasswordMiddleware>(sitePassword);
        _ = app.UseAuthorization();
        return app;
    }
}
