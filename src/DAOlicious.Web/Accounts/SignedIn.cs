using System.Security.Claims;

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
}
