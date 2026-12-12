using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Household;

/// <summary>
/// "Delete household" (wish 17f stage 2): an account deletes its own further household, or an
/// account of household one deletes another (abuse case), after typing the household's name.
/// </summary>
internal static class HouseholdDeleteEndpoints
{
    /// <summary>Where the settings list the households.</summary>
    internal const string Back = AccountEndpoints.SettingsPath + "/households";

    /// <summary>Maps the route.</summary>
    public static void MapHouseholdDeleteEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/account/delete-household", async (
            IFormCollection form, HttpContext ctx, AccountStore store, UserManager<Account> users,
            SignInManager<Account> signIn, HouseholdDeletion deletion) =>
        {
            if (AccessEndpoints.Me(ctx, store, users) is not { } me)
            {
                return Results.Forbid();
            }

            var id = form["id"].ToString();
            if (!HouseholdDeletion.MayDelete(me, id) || deletion.Find(id) is not { } entry)
            {
                return Results.LocalRedirect(Back);
            }

            if (!HouseholdDeletion.IsConfirmed(entry, form["name"]))
            {
                return Results.LocalRedirect(AccountEndpoints.WithQuery(Back, "fehler=haushalt-name"));
            }

            var own = HouseholdInvites.HouseholdOf(me) == id;
            var result = deletion.Delete(id);
            if (result == HouseholdDeleteResult.Failed)
            {
                // Nothing that matters is gone yet: the household stays, the person can try again.
                return Results.LocalRedirect(AccountEndpoints.WithQuery(Back, "fehler=haushalt-loeschen"));
            }

            if (!own)
            {
                // NotListed: a double submit or a parallel delete removed it, not this request.
                return Results.LocalRedirect(result == HouseholdDeleteResult.Deleted ? AccountEndpoints.WithQuery(Back, "entfernt=haushalt") : Back);
            }

            // The own household is gone (by this request or a parallel one): sign out.

            await signIn.SignOutAsync().ConfigureAwait(false);
            ctx.Response.Headers["Clear-Site-Data"] = "\"cache\", \"storage\"";
            return Results.LocalRedirect(AccountEndpoints.SignInPath + "?geloescht=haushalt");
        });
    }
}
