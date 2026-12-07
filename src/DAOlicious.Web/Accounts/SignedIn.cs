using System.Security.Claims;
using DAOlicious.Web.Security;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Accounts;

/// <summary>Who is signed in for a request (null with the site password only or without access).</summary>
public static class SignedIn
{
    /// <summary>The signed-in account (a copy), or null.</summary>
    public static Account? Account(HttpContext? context) =>
        context?.User.Identity?.IsAuthenticated == true
        && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id
        && context.RequestServices.GetService<AccountStore>() is { } store
            ? store.Find(id)
            : null;

    /// <summary>The person (<c>profiles.json</c> id) of the signed-in account, or null.</summary>
    public static string? PersonId(HttpContext? context) => Account(context)?.ProfileId;

    /// <summary>
    /// True when the request may open the app's pages: signed in, or an instance that needs no
    /// sign-in (local runs, no account yet). False for a stranger on a page open on purpose.
    /// </summary>
    public static bool CanOpenApp(HttpContext? context) =>
        context is not null
        && (context.User.Identity?.IsAuthenticated == true
            || (context.RequestServices.GetService<IOptions<SitePasswordOptions>>() is { } options
                && context.RequestServices.GetService<AccountStore>() is { } store
                && SitePasswordMiddleware.IsOpenToEveryone(options.Value, store)));
}
