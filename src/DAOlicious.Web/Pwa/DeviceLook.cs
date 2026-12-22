using System.Security.Cryptography;
using System.Text;
using DAOlicious.Web.Accounts;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace DAOlicious.Web.Pwa;

/// <summary>
/// The device's part of how a page looks (ADR 0089 point 5): language, theme, a dish being
/// picked, hints already seen and the form keys all live in cookies, which <see cref="DataStamp"/>
/// does not cover. The service worker (<c>wwwroot/sw.js</c>) opens a stored page at once only
/// when it was made for the cookies the device has now.
/// </summary>
public static class DeviceLook
{
    /// <summary>Response header next to <see cref="DataStamp.Header"/>.</summary>
    public const string Header = "X-DAO-Look";

    /// <summary>
    /// Hash of the cookies the device sends after this answer: those of the request with the
    /// answer's own changes. All of them instead of a list, so a new preference cannot be
    /// forgotten; only the sign-in is left out, because it renews itself and the stamp names the person.
    /// </summary>
    public static string Of(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var cookies = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in context.Request.Cookies)
        {
            cookies[name] = value;
        }

        foreach (var set in context.Response.GetTypedHeaders().SetCookie)
        {
            // A cookie for one path only is not sent with the other pages.
            if (set.Path != "/")
            {
                continue;
            }

            var name = set.Name.ToString();
            if (IsDeleted(set))
            {
                _ = cookies.Remove(name);
            }
            else
            {
                cookies[name] = Uri.UnescapeDataString(set.Value.ToString());
            }
        }

        var text = new StringBuilder();
        foreach (var (name, value) in cookies)
        {
            if (!name.StartsWith(AccountSetup.CookieName, StringComparison.Ordinal))
            {
                _ = text.Append(name).Append('=').Append(value).Append('\n');
            }
        }

        // Hashed, because the values name people and hold the form key.
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())).AsSpan(0, 8));
    }

    private static bool IsDeleted(SetCookieHeaderValue set) =>
        StringSegment.IsNullOrEmpty(set.Value) || set.MaxAge <= TimeSpan.Zero || set.Expires <= DateTimeOffset.UnixEpoch;
}
