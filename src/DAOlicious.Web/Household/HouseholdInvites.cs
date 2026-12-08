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
    /// exist (any more) or this app cannot keep further households: then no account is made.
    /// </summary>
    public static HouseholdStores? Join(Invitation? invitation, HouseholdRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return invitation is not { StartsHousehold: true } starting
            ? registry.Find(invitation?.HouseholdId)
            : Start(registry, starting.NewHousehold);
    }

    private static HouseholdStores? Start(HouseholdRegistry registry, string? name) =>
        registry.Index is { } index ? registry.Find(index.Create(name).Id) : null;
}
