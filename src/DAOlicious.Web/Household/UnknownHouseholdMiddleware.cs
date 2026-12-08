using System.Security.Claims;
using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Household;

/// <summary>
/// Signs out an account whose household does not exist (any more) instead of failing every
/// page with a server error (ADR 0036, precondition for wish 17c): the request goes on as a
/// stranger, so the access gate sends it to the sign-in page. Nothing of another household is
/// ever shown for it.
/// </summary>
/// <param name="next">The rest of the pipeline.</param>
public sealed class UnknownHouseholdMiddleware(RequestDelegate next)
{
    /// <summary>Checks the signed-in account's household, then continues.</summary>
    public async Task InvokeAsync(HttpContext context, HouseholdRegistry households)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(households);
        if (SignedIn.Account(context) is { HouseholdId: { } id } && households.Find(id) is null)
        {
            await context.RequestServices.GetRequiredService<SignInManager<Account>>().SignOutAsync().ConfigureAwait(false);
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
        }

        await next(context).ConfigureAwait(false);
    }
}
