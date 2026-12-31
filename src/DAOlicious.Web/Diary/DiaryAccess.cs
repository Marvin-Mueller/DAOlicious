using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Diary;

/// <summary>
/// Whose diary a request may see (ADR 0025): the account's own person, and people no account
/// is linked to (a child, a guest). Someone whose account was removed keeps a private diary until
/// they are invited again. Without a signed-in account (local runs, no accounts yet)
/// every diary is visible. Every diary page and endpoint asks here.
/// </summary>
public static class DiaryAccess
{
    /// <summary>People whose diary may be seen, in profile order; the account's own person first.</summary>
    /// <param name="people">Everyone known.</param>
    /// <param name="accounts">Every account of the household.</param>
    /// <param name="me">The signed-in account, or null.</param>
    /// <param name="kept">People whose account was removed (<see cref="AccountStore.KeptPeople"/>).</param>
    public static IReadOnlyList<PersonProfile> Visible(
        IReadOnlyList<PersonProfile> people, IReadOnlyList<Account> accounts, Account? me, IReadOnlySet<string>? kept = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(accounts);
        if (me is null)
        {
            return people;
        }

        var linked = accounts
            .Where(a => a.Id != me.Id && !string.IsNullOrEmpty(a.ProfileId))
            .Select(a => a.ProfileId)
            .ToHashSet(StringComparer.Ordinal);
        return
        [
            .. people.Where(p => p.Id == me.ProfileId),
            .. people.Where(p => p.Id != me.ProfileId && !linked.Contains(p.Id) && kept?.Contains(p.Id) != true),
        ];
    }

    /// <summary>The people this request may see.</summary>
    public static IReadOnlyList<PersonProfile> Visible(HttpContext? context, IReadOnlyList<PersonProfile> people) =>
        Visible(people, context?.RequestServices.CurrentAccounts() ?? [], SignedIn.Account(context), context?.RequestServices.CurrentKeptPeople());

    /// <summary>The visible person with this id, or null.</summary>
    public static PersonProfile? Find(HttpContext? context, IReadOnlyList<PersonProfile> people, string? personId) =>
        Visible(context, people).FirstOrDefault(p => string.Equals(p.Id, personId, StringComparison.Ordinal));

    /// <summary>Whether only this account sees the person's diary (it is linked to the person).</summary>
    public static bool IsPrivate(HttpContext? context, string personId) =>
        SignedIn.Account(context) is { } me && string.Equals(me.ProfileId, personId, StringComparison.Ordinal);
}
