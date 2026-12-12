using DAOlicious.Web.Accounts;
using Microsoft.AspNetCore.Identity;

namespace DAOlicious.Web.Household;

/// <summary>
/// What the signed-in account sees of households in Settings: household one lists the other
/// households (<see cref="Others"/>), an invited household only its own entry (<see cref="Own"/>).
/// Shared by the row in the household section and the page it opens.
/// </summary>
/// <param name="Me">The signed-in account.</param>
/// <param name="Own">The account's own household when it was invited, else null.</param>
/// <param name="Others">The further households, for household one only.</param>
internal sealed record HouseholdsView(Account Me, HouseholdEntry? Own, IReadOnlyList<HouseholdEntry> Others)
{
    /// <summary>Whether the account may start and delete other households (household one).</summary>
    public bool IsOperator => HouseholdInvites.MayStartHousehold(Me);

    /// <summary>The view for the request, or null when nobody is signed in.</summary>
    public static HouseholdsView? For(HttpContext? context, AccountStore accounts)
    {
        if (context is null
            || AccessEndpoints.Me(context, accounts, context.RequestServices.GetRequiredService<UserManager<Account>>()) is not { } me)
        {
            return null;
        }

        var deletion = context.RequestServices.GetRequiredService<HouseholdDeletion>();
        return HouseholdInvites.MayStartHousehold(me)
            ? new HouseholdsView(me, null, deletion.All())
            : new HouseholdsView(me, deletion.Find(me.HouseholdId), []);
    }
}
