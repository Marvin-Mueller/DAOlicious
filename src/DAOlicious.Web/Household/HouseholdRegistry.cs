using DAOlicious.Web.Accounts;

namespace DAOlicious.Web.Household;

/// <summary>
/// Knows every household and hands out its stores (ADR 0036, decision 3): household one
/// (<see cref="HomeId"/>) in the existing data directory and the further households of
/// <c>households.json</c> (<see cref="HouseholdIndex"/>), each built once on first
/// use and kept, so its gate and file caches live as long as the app.
/// </summary>
/// <param name="home">The stores of household one.</param>
/// <param name="index">The index of further households; null = only household one.</param>
/// <param name="build">Builds the stores of a listed household in its folder.</param>
public sealed class HouseholdRegistry(
    HouseholdStores home, HouseholdIndex? index = null, Func<HouseholdEntry, string, HouseholdStores>? build = null)
{
    /// <summary>Id of household one, the existing data directory; also for accounts without a household.</summary>
    public const string HomeId = "home";

    private static readonly object CurrentKey = new();

    /// <summary>Id of the agent's demo household (ADR 0038 stage 2).</summary>
    public const string DemoId = "agent-demo";

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<HouseholdStores>> _further = new(StringComparer.Ordinal);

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
    /// and the ones of <c>households.json</c>. The agent's demo household is not among them:
    /// it is built afresh from demo data after every start (ADR 0038).
    /// </summary>
    public IReadOnlyList<HouseholdStores> Kept =>
        [Home, .. (index?.All() ?? []).Select(e => Find(e.Id)).OfType<HouseholdStores>()];

    /// <summary>The index of further households, or null when this app keeps only household one.</summary>
    public HouseholdIndex? Index => index;

    /// <summary>
    /// Whether household one is the only one for certain, for what is allowed for private use alone.
    /// The agent's demo household does not count.
    /// </summary>
    public bool IsOnlyHousehold => index?.IsSurelyEmpty() ?? true;

    /// <summary>The household with this id, or null when there is none.</summary>
    /// <param name="id">Household id; null or empty means household one.</param>
    public HouseholdStores? Find(string? id) => id switch
    {
        null or "" or HomeId => Home,
        DemoId => Demo,
        _ => Further(id),
    };

    /// <summary>Forgets the built stores of a deleted household, so nothing hands them out again.</summary>
    public void Forget(string id) => _ = _further.TryRemove(id, out _);

    private HouseholdStores? Further(string id)
    {
        if (_further.TryGetValue(id, out var known))
        {
            return known.Value;
        }

        if (build is null || index?.Find(id) is not { } entry)
        {
            return null;
        }

        var dir = index.DirectoryOf(entry);
        return _further.GetOrAdd(id, _ => new Lazy<HouseholdStores>(() => build(entry, dir))).Value;
    }

    /// <summary>
    /// The kept household whose shopping share link is <paramref name="token"/>, or null. Few
    /// households, so they are asked in turn instead of keeping a global link index (ADR 0036
    /// decision 6, amended); each compares in constant time.
    /// </summary>
    public HouseholdStores? OwnerOfShareLink(string? token) =>
        string.IsNullOrEmpty(token) ? null : Kept.FirstOrDefault(h => h.Share.Find(token) is not null);

    /// <summary>
    /// The household whose host link (docs/features/host-guide.md) is <paramref name="token"/>, with the
    /// link, or null once it is ended or past. The demo household counts too, so its links can be tried.
    /// </summary>
    public (HouseholdStores Household, EatingOut.HostGuideLink Link)? OwnerOfHostLink(string? token, DateOnly today)
    {
        foreach (var household in Kept.Concat(Demo is { } demo ? [demo] : []))
        {
            if (household.HostGuides.Find(token, today) is { } link)
            {
                return (household, link);
            }
        }

        return null;
    }

    /// <summary>
    /// Makes <paramref name="household"/> the request's household before anything resolves a
    /// store: for requests that carry a token instead of a sign-in cookie (extension, app).
    /// </summary>
    public static void Pin(HttpContext context, HouseholdStores household)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(household);
        context.Items[CurrentKey] = household;
    }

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
    /// The household that made the guest link <paramref name="token"/>, also when the link was
    /// replaced or its meal is over (the page decides what it still shows), or null. The demo
    /// household counts too, so its links can be tried.
    /// </summary>
    public HouseholdStores? OwnerOfGuestLink(string? token) =>
        Kept.Concat(Demo is { } demo ? [demo] : []).FirstOrDefault(h => h.GuestInvites.Lookup(token) is not null);

    /// <summary>
    /// Runs the rest of the request in <paramref name="household"/> and then gives the request its
    /// own household back, so a page rendered afterwards (an error page) shows nothing of the other.
    /// </summary>
    public static async Task RunAsAsync(HttpContext context, HouseholdStores household, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var had = context.Items.TryGetValue(CurrentKey, out var own);
        Pin(context, household);
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            if (had)
            {
                context.Items[CurrentKey] = own;
            }
            else
            {
                _ = context.Items.Remove(CurrentKey);
            }
        }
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
