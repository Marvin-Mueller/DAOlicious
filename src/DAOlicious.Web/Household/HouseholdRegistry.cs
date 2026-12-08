using DAOlicious.Web.Accounts;

namespace DAOlicious.Web.Household;

/// <summary>
/// Knows every household and hands out its stores (ADR 0036, decision 3). Today there is
/// exactly one, household one (<see cref="HomeId"/>) in the existing data directory; the
/// index of further households (<c>households.json</c>) comes with wish 17c.
/// </summary>
/// <param name="home">The stores of household one.</param>
public sealed class HouseholdRegistry(HouseholdStores home)
{
    /// <summary>Id of household one, the existing data directory; also for accounts without a household.</summary>
    public const string HomeId = "home";

    private static readonly object CurrentKey = new();

    /// <summary>Id of the agent's demo household (ADR 0038 stage 2).</summary>
    public const string DemoId = "agent-demo";

    private HouseholdStores? _demo;

    /// <summary>Household one.</summary>
    public HouseholdStores Home { get; } = home;

    /// <summary>The agent's demo household once it is built, else null (ADR 0038).</summary>
    public HouseholdStores? Demo => Volatile.Read(ref _demo);

    /// <summary>Takes a freshly built demo household into use.</summary>
    public void UseDemo(HouseholdStores demo)
    {
        ArgumentNullException.ThrowIfNull(demo);
        Volatile.Write(ref _demo, demo);
    }

    /// <summary>
    /// The households whose data is kept and backed up (ADR 0036, decision 9): household one
    /// today; 17c adds the ones of <c>households.json</c>. The agent's demo household is not
    /// among them: it is built afresh from demo data after every start (ADR 0038).
    /// </summary>
    public IReadOnlyList<HouseholdStores> Kept => [Home];

    /// <summary>The household with this id, or null when there is none.</summary>
    /// <param name="id">Household id; null or empty means household one.</param>
    public HouseholdStores? Find(string? id) => id switch
    {
        null or "" or HomeId => Home,
        DemoId => Demo,
        _ => null,
    };

    /// <summary>
    /// The household of a request: the signed-in account's household, household one without
    /// an account (site password, open instance) and outside a request (start-up, background
    /// jobs, tests). Remembered for the rest of the request.
    /// </summary>
    /// <exception cref="UnknownHouseholdException">The account names a household that does not exist.</exception>
    public HouseholdStores For(HttpContext? context)
    {
        if (context is null)
        {
            return Home;
        }

        if (context.Items.TryGetValue(CurrentKey, out var known) && known is HouseholdStores remembered)
        {
            return remembered;
        }

        // The agent key works on the demo household only, never on home (ADR 0038).
        var id = Security.AgentAccessMiddleware.IsAgent(context) ? DemoId : SignedIn.Account(context)?.HouseholdId;
        var stores = Find(id) ?? throw new UnknownHouseholdException(id!);
        context.Items[CurrentKey] = stores;
        return stores;
    }

    /// <summary>
    /// Fixes the household of a request that is signed in by other means than the cookie (an
    /// app's device token, ADR 0037): from here on <see cref="For"/> answers the account's
    /// household, even if something earlier in the request asked before the token was checked.
    /// </summary>
    /// <exception cref="UnknownHouseholdException">The account names a household that does not exist.</exception>
    public HouseholdStores Pin(HttpContext context, Account account)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(account);
        var stores = Find(account.HouseholdId) ?? throw new UnknownHouseholdException(account.HouseholdId!);
        context.Items[CurrentKey] = stores;
        return stores;
    }
}

/// <summary>An account points at a household the registry does not know (never shown as data of another).</summary>
public sealed class UnknownHouseholdException : InvalidOperationException
{
    /// <summary>Without details.</summary>
    public UnknownHouseholdException()
        : base("Unknown household.")
    {
    }

    /// <summary>For the household id that is unknown.</summary>
    /// <param name="id">The unknown id.</param>
    public UnknownHouseholdException(string id)
        : base($"Unknown household '{id}'.")
    {
    }

    /// <summary>With an inner exception.</summary>
    public UnknownHouseholdException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
