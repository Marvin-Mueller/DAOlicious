using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.DataProtection;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Hands a secret (extension token, invitation link) from the form post to the next page view exactly
/// once: an encrypted, short-lived cookie for the settings page that the page deletes when
/// it shows it. Unlike a query string it ends up in no history, log or referrer.
/// </summary>
public static class OneTimeSecret
{
    private const string CookiePrefix = "dao-once-";
    /// <summary>Kind for the extension token.</summary>
    public const string ExtensionToken = "token";

    /// <summary>Kind for a new invitation or device link.</summary>
    public const string InvitationLink = "link";

    /// <summary>Kind for a new link that starts a household.</summary>
    public const string HouseholdLink = "household";

    /// <summary>Kind for a new guest link of a meal (docs/features/guests.md).</summary>
    public const string GuestLink = "guest";

    /// <summary>Kind for a new link for whoever cooks for the household (docs/features/host-guide.md).</summary>
    public const string HostLink = "host";

    /// <summary>Kind for a new agent key (ADR 0038).</summary>
    public const string AgentKey = "agent";

    /// <summary>Kind for a new share key of the iPhone image Shortcut (ADR 0081).</summary>
    public const string ShareKey = "share";

    /// <summary>On a page that shows something only once, like a secret: the service worker (<c>wwwroot/sw.js</c>) must not store it.</summary>
    public const string OnceHeader = "X-DAO-Once";

    private const string Purpose = "DAOlicious.Accounts.OneTimeSecret";

    /// <summary>Stores <paramref name="secret"/> of a <paramref name="kind"/> for the next view of <paramref name="path"/>.</summary>
    public static void Put(HttpContext context, string kind, string secret, string path)
    {
        ArgumentNullException.ThrowIfNull(context);
        var protector = context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);
        context.Response.Cookies.Append(CookiePrefix + kind, protector.Protect(secret), new CookieOptions
        {
            Path = path,
            HttpOnly = true,
            Secure = context.Request.IsHttps || context.Request.Headers["X-Forwarded-Proto"] == "https",
            SameSite = SameSiteMode.Strict,
            MaxAge = TimeSpan.FromMinutes(2),
        });
    }

    /// <summary>True when a secret of <paramref name="kind"/> waits for this request (without taking it).</summary>
    public static bool IsWaiting(HttpContext? context, string kind) =>
        context?.Request.Cookies.ContainsKey(CookiePrefix + kind) == true;

    /// <summary>Reads and deletes the secret; null when there is none, it was tampered with or the page is only loaded ahead.</summary>
    public static string? Take(HttpContext context, string kind, string path)
    {
        ArgumentNullException.ThrowIfNull(context);
        // A page loaded ahead is seen by nobody yet: the secret waits for the real view.
        if (UsageCounting.IsPrefetch(context.Request)
            || !context.Request.Cookies.TryGetValue(CookiePrefix + kind, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (!context.Response.HasStarted)
        {
            context.Response.Cookies.Delete(CookiePrefix + kind, new CookieOptions { Path = path });
            context.Response.Headers[OnceHeader] = "1";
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
