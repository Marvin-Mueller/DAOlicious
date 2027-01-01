using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The household's walking order through one market: department keys, first walked first.</summary>
/// <param name="MarketId">OSM id of the market ("node/123").</param>
/// <param name="Departments">Department keys (<see cref="ShoppingDepartments"/>) in the household's order.</param>
public sealed record MarketWalkOrder(string MarketId, IReadOnlyList<string> Departments);

/// <summary>An aisle the household wrote down for an item in one market ("Gang 4", ADR 0079).</summary>
/// <param name="MarketId">OSM id of the market.</param>
/// <param name="Item">Merge key of the item (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Aisle">What was written down, trimmed (at most <see cref="MarketWalkOrderStore.MaxAisleLength"/>).</param>
/// <param name="At">When it was written down.</param>
public sealed record AisleNote(string MarketId, string Item, string Aisle, DateTimeOffset At);

/// <summary>
/// What the household knows about the way through a store, shared by everyone and kept when a
/// market stops being a favourite (also in the backup): "our walking order" set by hand in
/// <c>market-walk-orders.json</c>, the ticks of past trips in <c>market-walks.json</c> that the
/// order is learnt from, and the aisles written down per item in <c>market-aisles.json</c>
/// (ADR 0079). There is no order per chain: we have no source for it and a guessed one would
/// mislead. A hand-set order wins over the learnt one, the learnt one over the default.
/// Ticks without a chosen market are kept under the empty market id and order the list when no
/// market is chosen. Runtime path: file reads and writes and the pure <see cref="WalkLearning"/>.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class MarketWalkOrderStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "market-walk-orders.json";

    /// <summary>Ticks of past trips, next to the walking orders.</summary>
    public const string WalksFileName = "market-walks.json";

    /// <summary>Aisles written down per item and market, next to the walking orders.</summary>
    public const string AislesFileName = "market-aisles.json";

    /// <summary>Most ticks kept per market (well over <see cref="WalkLearning.MaxTrips"/> long trips).</summary>
    public const int MaxTicksPerMarket = 400;

    /// <summary>Most ticks kept in all; the markets walked least recently go first.</summary>
    public const int MaxTicks = 4000;

    /// <summary>Most aisles kept; the oldest go first.</summary>
    public const int MaxAisles = 1000;

    /// <summary>Longest aisle text ("Kühlregal hinten links").</summary>
    public const int MaxAisleLength = 24;

    /// <summary>A tick of the same item within this time is the same tick sent again.</summary>
    public static readonly TimeSpan Replay = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<MarketWalkOrder> _file = new(filePath, stamp);
    private readonly JsonListFile<WalkTick> _walks = new(Sibling(filePath, WalksFileName), stamp);
    private readonly JsonListFile<AisleNote> _aisles = new(Sibling(filePath, AislesFileName), stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>
    /// The walking order at a market, made whole: the household's own, else the learnt one;
    /// null when it walks the default order.
    /// </summary>
    public IReadOnlyList<string>? For(string? marketId) => Manual(marketId) ?? Learned(marketId).Departments;

    /// <summary>The order the household set by hand for a market, made whole; null when none.</summary>
    public IReadOnlyList<string>? Manual(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return null;
        }

        lock (_gate)
        {
            var stored = Load().FirstOrDefault(o => o.MarketId == marketId);
            return stored is null || ShoppingDepartments.IsDefault(stored.Departments)
                ? null
                : ShoppingDepartments.Complete(stored.Departments);
        }
    }

    /// <summary>What the trips through a market taught (null or empty: trips without a market).</summary>
    public LearnedWalk Learned(string? marketId)
    {
        var market = marketId?.Trim() ?? "";
        lock (_gate)
        {
            return WalkLearning.Learn(LoadWalks().Where(t => t.MarketId == market));
        }
    }

    /// <summary>When lines were ticked off, at any market: the days the household shops on (<see cref="ShoppingDay"/>).</summary>
    public IReadOnlyList<DateTimeOffset> TickTimes()
    {
        lock (_gate)
        {
            return [.. LoadWalks().Select(t => t.At)];
        }
    }

    /// <summary>When lines were ticked off at some of the markets (ids).</summary>
    public IReadOnlyList<DateTimeOffset> TickTimesAt(IReadOnlyCollection<string> marketIds)
    {
        lock (_gate)
        {
            return [.. LoadWalks().Where(t => marketIds.Contains(t.MarketId)).Select(t => t.At)];
        }
    }

    /// <summary>When a line was last ticked off at a market; null when never.</summary>
    public DateTimeOffset? LastTickAt(string marketId)
    {
        lock (_gate)
        {
            return LoadWalks().Where(t => t.MarketId == marketId).Max(t => (DateTimeOffset?)t.At);
        }
    }

    /// <summary>On how many days the household ticked lines off at each market (market id), as far as ticks are kept.</summary>
    public IReadOnlyDictionary<string, int> TripDays()
    {
        lock (_gate)
        {
            return LoadWalks()
                .Where(t => t.MarketId.Length > 0)
                .GroupBy(t => t.MarketId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(t => DateOnly.FromDateTime(t.At.UtcDateTime)).Distinct().Count(), StringComparer.Ordinal);
        }
    }

    /// <summary>How lines are ordered inside a department at a market: learnt positions and aisles.</summary>
    public WalkSort Within(string? marketId) => WalkLearning.Sort(Learned(marketId), Aisles(marketId));

    /// <summary>Item key -> aisle written down for a market.</summary>
    public IReadOnlyDictionary<string, string> Aisles(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        lock (_gate)
        {
            return LoadAisles().Where(a => a.MarketId == marketId).ToDictionary(a => a.Item, a => a.Aisle, StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// Keeps ticks of a trip. The same item ticked again at the same market within
    /// <see cref="Replay"/> is a sync sent twice and is skipped.
    /// </summary>
    public void Record(IEnumerable<WalkTick> ticks)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        List<WalkTick> fresh = [.. ticks.Where(t => t is { Item.Length: > 0 }).Select(t => t with { MarketId = t.MarketId?.Trim() ?? "" })];
        if (fresh.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            var all = LoadWalks();
            var added = false;
            foreach (var tick in fresh.OrderBy(t => t.At))
            {
                if (!all.Any(t => t.MarketId == tick.MarketId && t.Item == tick.Item && (t.At - tick.At).Duration() < Replay))
                {
                    all.Add(tick);
                    added = true;
                }
            }

            if (added)
            {
                _walks.Save(Trim(all));
            }
        }
    }

    /// <summary>
    /// A line ticked back to open: its latest tick from the last <see cref="WalkLearning.Gap"/>
    /// is dropped, so a slip of the finger teaches nothing. Older ticks stay.
    /// </summary>
    public void Untick(IEnumerable<string> items, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(items);
        var keys = items.Where(i => i.Length > 0).ToHashSet(StringComparer.Ordinal);
        if (keys.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            var all = LoadWalks();
            var drop = all
                .Where(t => keys.Contains(t.Item) && now - t.At <= WalkLearning.Gap)
                .GroupBy(t => t.Item, StringComparer.Ordinal)
                .Select(g => g.MaxBy(t => t.At))
                .ToHashSet();
            if (drop.Count > 0)
            {
                _walks.Save([.. all.Where(t => !drop.Contains(t))]);
            }
        }
    }

    /// <summary>Forgets what the trips through a market taught; the hand-set order and aisles stay.</summary>
    public void Forget(string? marketId)
    {
        var market = marketId?.Trim() ?? "";
        lock (_gate)
        {
            var all = LoadWalks();
            if (all.RemoveAll(t => t.MarketId == market) > 0)
            {
                _walks.Save(all);
            }
        }
    }

    /// <summary>Writes down the aisle of an item at a market; empty text removes it.</summary>
    public void SetAisle(string? marketId, string? item, string? aisle, DateTimeOffset at)
    {
        var key = ShoppingList.KeyOf(item ?? "");
        var text = WalkLearning.Aisle(aisle);
        if (string.IsNullOrWhiteSpace(marketId) || key.Length == 0 || key.Length > ShoppingListStore.MaxNameLength || text.Length > MaxAisleLength)
        {
            return;
        }

        lock (_gate)
        {
            var all = LoadAisles();
            var removed = all.RemoveAll(a => a.MarketId == marketId && a.Item == key) > 0;
            if (text.Length > 0)
            {
                all.Add(new AisleNote(marketId, key, text, at));
            }
            else if (!removed)
            {
                return;
            }

            _aisles.Save([.. all.OrderByDescending(a => a.At).Take(MaxAisles)]);
        }
    }

    /// <summary>
    /// Moves a department one place up or down in the market's order, starting from the order the
    /// list shows (the learnt one while none was set by hand). Back at the default order the entry
    /// is removed, so later changes to the default reach this market again.
    /// </summary>
    public void Move(string? marketId, string? department, bool up) =>
        Change(marketId, order => ShoppingDepartments.Move(order, department, up));

    /// <summary>Puts a department at a place of the market's order (dragged there), else as <see cref="Move"/>.</summary>
    public void MoveTo(string? marketId, string? department, int place) =>
        Change(marketId, order => ShoppingDepartments.MoveTo(order, department, place));

    private void Change(string? marketId, Func<IReadOnlyList<string>?, IReadOnlyList<string>> move)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return;
        }

        var learned = Learned(marketId).Departments;
        lock (_gate)
        {
            var all = Load();
            var current = all.FirstOrDefault(o => o.MarketId == marketId)?.Departments ?? learned;
            Save(all, marketId, move(current));
        }
    }

    /// <summary>Back to the default order for a market.</summary>
    public void Reset(string? marketId)
    {
        if (string.IsNullOrWhiteSpace(marketId))
        {
            return;
        }

        lock (_gate)
        {
            Save(Load(), marketId, ShoppingDepartments.Order);
        }
    }

    private void Save(List<MarketWalkOrder> all, string marketId, IReadOnlyList<string> order)
    {
        var removed = all.RemoveAll(o => o.MarketId == marketId) > 0;
        if (!ShoppingDepartments.IsDefault(order))
        {
            all.Add(new MarketWalkOrder(marketId, [.. order]));
        }
        else if (!removed)
        {
            return;
        }

        _file.Save(all);
    }

    private List<MarketWalkOrder> Load() =>
        [.. _file.Load(o => o is { MarketId.Length: > 0, Departments.Count: > 0 }) ?? []];

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<WalkTick> LoadWalks() => [.. (_walks.Load(IsValid) ?? []).Where(IsValid)];

    private List<AisleNote> LoadAisles() => [.. (_aisles.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(WalkTick t) => t is { MarketId: not null, Item.Length: > 0, Department: not null };

    private static bool IsValid(AisleNote a) => a is { MarketId.Length: > 0, Item.Length: > 0, Aisle.Length: > 0 };

    /// <summary>The newest ticks per market, and in all the markets walked most recently.</summary>
    private static List<WalkTick> Trim(List<WalkTick> all) =>
        [.. all
            .GroupBy(t => t.MarketId, StringComparer.Ordinal)
            .OrderByDescending(g => g.Max(t => t.At))
            .SelectMany(g => g.OrderByDescending(t => t.At).Take(MaxTicksPerMarket))
            .Take(MaxTicks)
            .OrderBy(t => t.At)];

    private static string Sibling(string filePath, string name) =>
        Path.Combine(Path.GetDirectoryName(filePath) ?? "", name);
}
