using Microsoft.AspNetCore.DataProtection;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Hands a secret (the extension token) from the form post to the next page view exactly
/// once: an encrypted, short-lived cookie for the settings page that the page deletes when
/// it shows it. Unlike a query string it ends up in no history, log or referrer.
/// </summary>
public static class OneTimeSecret
{
    private const string CookieName = "dao-once";
    private const string Purpose = "DAOlicious.Accounts.OneTimeSecret";

    /// <summary>Stores <paramref name="secret"/> for the next view of <paramref name="path"/>.</summary>
    public static void Put(HttpContext context, string secret, string path)
    {
        ArgumentNullException.ThrowIfNull(context);
        var protector = context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);
        context.Response.Cookies.Append(CookieName, protector.Protect(secret), new CookieOptions
        {
            Path = path,
            HttpOnly = true,
            Secure = context.Request.IsHttps || context.Request.Headers["X-Forwarded-Proto"] == "https",
            SameSite = SameSiteMode.Strict,
            MaxAge = TimeSpan.FromMinutes(2),
        });
    }

    /// <summary>Reads and deletes the secret; null when there is none (or it was tampered with).</summary>
    public static string? Take(HttpContext context, string path)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (!context.Response.HasStarted)
        {
            context.Response.Cookies.Delete(CookieName, new CookieOptions { Path = path });
        }

        try
        {
            return context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
