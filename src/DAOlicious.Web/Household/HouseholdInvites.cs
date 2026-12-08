using DAOlicious.Web.Accounts;

namespace DAOlicious.Web.Household;

/// <summary>
/// Who may invite whom into which household (wish 17c, ADR 0036 decisions 4 and 7): a new
/// account joins the inviter's household; only accounts of household one, the operator
/// household, may start a new one. The new household is created when its first passkey is
/// saved, never when the link is made.
/// </summary>
public static class HouseholdInvites
{
    /// <summary>Longest name of a new household.</summary>
    public const int MaxNameLength = 60;

    /// <summary>The household id of an account (household one when none is set).</summary>
    public static string HouseholdOf(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return account.HouseholdId ?? HouseholdRegistry.HomeId;
    }

    /// <summary>
    /// The household an invitation belongs to: the one it joins, or for a link that starts a
    /// new household, household one (whose account made it).
    /// </summary>
    public static string HouseholdOf(Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        return invitation.HouseholdId ?? HouseholdRegistry.HomeId;
    }

    /// <summary>
    /// Whether the account belongs to household one, the operator household: it may start new
    /// households and holds the app-wide agent key (ADR 0038).
    /// </summary>
    public static bool IsOperator(Account account) => HouseholdOf(account) == HouseholdRegistry.HomeId;

    /// <summary>Whether the account may create links that start a new household.</summary>
    public static bool MayStartHousehold(Account account) => IsOperator(account);

    /// <summary>Whether <paramref name="me"/> may remove <paramref name="target"/>: another account of the same household.</summary>
    public static bool MayRemove(Account me, Account? target)
    {
        ArgumentNullException.ThrowIfNull(me);
        return target is not null && target.Id != me.Id && HouseholdOf(target) == HouseholdOf(me);
    }

    /// <summary>Whether the account may see and end the invitation: made by them, or for their household.</summary>
    public static bool BelongsTo(Invitation invitation, Account account)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        ArgumentNullException.ThrowIfNull(account);
        return invitation.CreatedBy == account.Id || HouseholdOf(invitation) == HouseholdOf(account);
    }

    /// <summary>
    /// The household a new account with this invitation joins: a freshly created one for a
    /// link that starts a household, else the invitation's. Null when that household does not
    /// exist (any more), this app cannot keep further households, or the household limit of
    /// <paramref name="limits"/> is reached (wish 17f): then no account is made.
    /// </summary>
    public static HouseholdStores? Join(Invitation? invitation, HouseholdRegistry registry, SignUpLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return invitation is not { StartsHousehold: true } starting
            ? registry.Find(invitation?.HouseholdId)
            : Start(registry, starting.NewHousehold, limits ?? new SignUpLimits());
    }

    /// <summary>
    /// Whether <paramref name="me"/> may make another link that starts a household (wish 17f):
    /// an account of household one, below the household limit and its own open-link limit.
    /// </summary>
    public static bool MayCreateStartLink(Account me, AccountStore accounts, HouseholdRegistry registry, SignUpLimits limits) =>
        StartLinkLimit(me, accounts, registry, limits) is SignUpLimit.None;

    /// <summary>Which limit stops <paramref name="me"/> from making another start link (wish 17f).</summary>
    public static SignUpLimit StartLinkLimit(Account me, AccountStore accounts, HouseholdRegistry registry, SignUpLimits limits)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(limits);
        if (!MayStartHousehold(me) || registry.Index is not { } index)
        {
            return SignUpLimit.NotAllowed;
        }

        var open = accounts.OpenInvitations().Where(i => i.StartsHousehold).ToList();
        return limits.StartLinkLimit(index.All().Count, open.Count, open.Count(i => i.CreatedBy == me.Id));
    }

    /// <summary>Whether <paramref name="me"/>'s household may invite one more account (wish 17f).</summary>
    public static bool MayInviteAccount(Account me, AccountStore accounts, SignUpLimits limits)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(limits);
        var household = HouseholdOf(me);
        var open = accounts.OpenInvitations().Count(i => !i.StartsHousehold && i.ForAccountId is null && HouseholdOf(i) == household);
        return limits.MayInviteAccount(accounts.OfHousehold(household).Count, open);
    }

    private static HouseholdStores? Start(HouseholdRegistry registry, string? name, SignUpLimits limits) =>
        registry.Index is { } index && limits.MayStartHousehold(index.All().Count) ? registry.Find(index.Create(name).Id) : null;
}
