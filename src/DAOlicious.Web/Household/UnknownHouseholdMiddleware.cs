using System.Security.Claims;
using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Household;

/// <summary>
/// Settles the request's household before any endpoint resolves a store (ADR 0036,
/// preconditions for wish 17c):
/// <list type="bullet">
/// <item>An account whose household does not exist (any more) is signed out instead of failing
/// every page with a server error; the request goes on as a stranger, so the access gate sends
/// it to the sign-in page. So is a sign-in cookie whose account was deleted (wish 17f): until
/// the cookie's next stamp check it would otherwise count as household one's.</item>
/// <item>A request with a personal extension token (<c>X-DAO-Token</c>) or an app token
/// (<c>Authorization: Bearer</c>) works on that account's household: endpoint parameters are
/// bound before the endpoint checks the token, so without this they would be household one's.
/// A token of an account whose household is gone is refused.</item>
/// </list>
/// The token itself is still checked by the endpoint (throttling, configured token).
/// </summary>
/// <param name="next">The rest of the pipeline.</param>
public sealed class UnknownHouseholdMiddleware(RequestDelegate next)
{
    /// <summary>Settles the household, then continues.</summary>
    public async Task InvokeAsync(HttpContext context, HouseholdRegistry households, AccountStore accounts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(households);
        ArgumentNullException.ThrowIfNull(accounts);
        if (IsGone(context, households))
        {
            await context.RequestServices.GetRequiredService<SignInManager<Account>>().SignOutAsync().ConfigureAwait(false);
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
        }
        else if (context.User.Identity?.IsAuthenticated != true && TokenAccount(context, accounts) is { } owner)
        {
            if (households.Find(owner.HouseholdId) is not { } household)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            HouseholdRegistry.Pin(context, household);
        }

        await next(context).ConfigureAwait(false);
    }

    private static bool IsGone(HttpContext context, HouseholdRegistry households) =>
        context.User.Identity?.IsAuthenticated == true
        && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 }
        && (SignedIn.Account(context) is not { } account || (account.HouseholdId is { } id && households.Find(id) is null));

    private static Account? TokenAccount(HttpContext context, AccountStore accounts)
    {
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.Ordinal))
        {
            return null;
        }

        var header = context.Request.Headers.Authorization.FirstOrDefault();
        return header?.StartsWith("Bearer ", StringComparison.Ordinal) == true
            ? accounts.FindByDeviceToken(header["Bearer ".Length..].Trim())?.Account
            : accounts.FindByApiToken(context.Request.Headers["X-DAO-Token"].FirstOrDefault());
    }
}
