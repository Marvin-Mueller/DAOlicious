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
        var mayActFor = MayActFor(people, accounts, me);
        return me is null || kept is null ? mayActFor : [.. mayActFor.Where(p => p.Id == me.ProfileId || !kept.Contains(p.Id))];
    }

    /// <summary>
    /// People a request may do everyday things for that are not diary data, such as picking a dish:
    /// the account's own person first, and everyone no account is linked to, their diary kept or not.
    /// </summary>
    public static IReadOnlyList<PersonProfile> MayActFor(IReadOnlyList<PersonProfile> people, IReadOnlyList<Account> accounts, Account? me)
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
            .. people.Where(p => p.Id != me.ProfileId && !linked.Contains(p.Id)),
        ];
    }

    /// <summary>The people this request may see.</summary>
    public static IReadOnlyList<PersonProfile> Visible(HttpContext? context, IReadOnlyList<PersonProfile> people) =>
        Visible(people, context?.RequestServices.CurrentAccounts() ?? [], SignedIn.Account(context), context?.RequestServices.CurrentKeptPeople());

    /// <summary>The people this request may act for outside the diary.</summary>
    public static IReadOnlyList<PersonProfile> MayActFor(HttpContext? context, IReadOnlyList<PersonProfile> people) =>
        MayActFor(people, context?.RequestServices.CurrentAccounts() ?? [], SignedIn.Account(context));

    /// <summary>The visible person with this id, or null.</summary>
    public static PersonProfile? Find(HttpContext? context, IReadOnlyList<PersonProfile> people, string? personId) =>
        Visible(context, people).FirstOrDefault(p => string.Equals(p.Id, personId, StringComparison.Ordinal));

    /// <summary>Whether only this account sees the person's diary (it is linked to the person).</summary>
    public static bool IsPrivate(HttpContext? context, string personId) =>
        SignedIn.Account(context) is { } me && string.Equals(me.ProfileId, personId, StringComparison.Ordinal);
}
