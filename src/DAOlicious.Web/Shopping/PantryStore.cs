using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What is at home ("Zu Hause", docs/features/pantry.md), in <c>pantry.json</c> in the household
/// folder (ADR 0027; also in the backup and the export). One row per item key, shared by the
/// whole household; the rules are pure (<see cref="Pantry"/>). Pure display: the pantry never
/// changes a verdict. Runtime path: file reads and writes only. With <paramref name="staples"/>
/// and <paramref name="list"/>, every change that makes a staple run low puts it back on the
/// list in the same write (<see cref="Restock.Due"/>); with <paramref name="habits"/>, so does an
/// item the household buys regularly.
/// </summary>
public sealed class PantryStore(HouseholdFolder household, StapleStore? staples = null, ShoppingListStore? list = null, BuyingHabitStore? habits = null)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "pantry.json";

    /// <summary>Most items kept; the oldest rows go first.</summary>
    public const int MaxItems = 500;

    /// <summary>Largest amount accepted from the item sheet.</summary>
    public const double MaxAmount = 100_000;

    /// <summary>Longest unit accepted from the item sheet.</summary>
    public const int MaxUnitLength = 20;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<PantryItem> _file = household.ListFile<PantryItem>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Everything at home, in stored order.</summary>
    public IReadOnlyList<PantryItem> All()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>Puts ticked-off list entries away (<see cref="Pantry.PutAway"/>).</summary>
    public void PutAway(IReadOnlyList<ShoppingEntry> entries, DateOnly today) =>
        Change(all => Pantry.PutAway(all, entries, today));

    /// <summary>
    /// Puts a scanned product away (<see cref="Pantry.PutAwayProduct"/>); the name is cut to
    /// what the list accepts. True when the pantry changed.
    /// </summary>
    public bool PutAwayProduct(string? name, string? quantity, string department, DateOnly today)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length > ShoppingListStore.MaxNameLength)
        {
            clean = clean[..ShoppingListStore.MaxNameLength];
        }

        return clean.Length > 0 && Change(all => Pantry.PutAwayProduct(all, clean, quantity, department, today));
    }

    /// <summary>Adds what a walk along the shelves found and is not at home yet (<see cref="Pantry.TakeStock"/>).</summary>
    public bool TakeStock(IReadOnlyList<SeenFood> seen, DateOnly today) => Change(all => Pantry.TakeStock(all, seen, today));

    /// <summary>Adds an item by hand; overlong or empty names are ignored. True when it was added.</summary>
    public bool Add(string? name, string department, DateOnly today) =>
        (name ?? "").Trim().Length is > 0 and <= ShoppingListStore.MaxNameLength
        && Change(all => Pantry.Add(all, name!, department, today));

    /// <summary>
    /// Sets what is left and the opened date of an item. An amount outside 0 to
    /// <see cref="MaxAmount"/> or an overlong unit is ignored. True when something changed.
    /// </summary>
    public bool Update(string? key, double? amount, string? unit, DateOnly? opened)
    {
        if (amount is < 0 or > MaxAmount || (unit ?? "").Trim().Length > MaxUnitLength)
        {
            return false;
        }

        var left = amount is > 0 ? new PantryAmount(amount.Value, unit) : null;
        return Change(all => Pantry.Update(all, key ?? "", left, opened));
    }

    /// <summary>
    /// Takes out what a cooked recipe used (<see cref="Pantry.Used"/>, then
    /// <see cref="Pantry.TakeOut(IReadOnlyList{PantryItem}, IReadOnlyList{PantryUse}, IReadOnlyCollection{string}, DateOnly)"/>).
    /// Both run on the file's current rows inside the lock, so a parallel change is never
    /// overwritten with stale amounts; only keys of used rows count as "empty". Returns what
    /// happened to each used row and the staples that got a line on the list.
    /// </summary>
    public (IReadOnlyList<PantryTake> Takes, IReadOnlyList<Staple> Restocked) TakeOut(
        IReadOnlyList<ShoppingEntry> cooked, IReadOnlyCollection<string> emptyKeys, DateOnly today)
    {
        IReadOnlyList<PantryTake> takes = [];
        IReadOnlyList<Staple> restocked = [];
        _ = Change(
            all =>
            {
                var uses = Pantry.Used(all, cooked);
                takes = Pantry.Takes(all, uses, emptyKeys);
                return Pantry.TakeOut(all, uses, emptyKeys, today);
            },
            added => restocked = added);
        return (takes, restocked);
    }

    /// <summary>Removes rows a finished cooking had left as unclear (<see cref="Pantry.Emptied"/>); returns its takes as they are now.</summary>
    public (IReadOnlyList<PantryTake> Takes, IReadOnlyList<Staple> Restocked) Empty(IReadOnlyList<PantryTake> takes, IReadOnlyCollection<string> emptyKeys)
    {
        var now = takes;
        IReadOnlyList<Staple> restocked = [];
        _ = Change(
            all =>
            {
                now = Pantry.Emptied(all, takes, emptyKeys);
                var gone = now.Except(takes).Select(t => t.Before.Key).ToHashSet(StringComparer.Ordinal);
                return [.. all.Where(p => !gone.Contains(p.Key))];
            },
            added => restocked = added);
        return (now, restocked);
    }

    /// <summary>
    /// Puts back what cooking took out (<see cref="Pantry.PutBack"/>) and takes the staples it had
    /// put on the list off again, unless they still run low or somebody has ticked them off.
    /// </summary>
    /// <param name="since">What dishes finished after this one changed.</param>
    public void PutBack(IReadOnlyList<PantryTake> takes, IReadOnlyCollection<string> restocked, DateOnly cookedOn, IReadOnlyList<LaterTake>? since = null)
    {
        ArgumentNullException.ThrowIfNull(restocked);
        lock (_gate)
        {
            _ = Change(all => Pantry.PutBack(all, takes, cookedOn, since));
            if (staples is not null && list is not null && restocked.Count > 0)
            {
                var rows = Load();
                var low = WithRegular(staples).Where(s => Restock.IsLow(s, rows.Find(r => r.Key == s.Key))).Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
                list.RemoveRestock([.. restocked.Where(key => !low.Contains(key))]);
            }
        }
    }

    /// <summary>Puts cooked portions of a dish into the freezer (<see cref="Freezer.PutIn"/>).</summary>
    public bool PutInFreezer(string recipeId, string title, int portions, DateOnly today) =>
        Change(all => Freezer.PutIn(all, recipeId, title, portions, today));

    /// <summary>Takes portions of a dish out of the freezer (<see cref="Freezer.TakeOut"/>).</summary>
    public bool TakeOutOfFreezer(string recipeId, int portions) =>
        Change(all => Freezer.TakeOut(all, recipeId, portions));

    /// <summary>Takes portions back that were just put in (<see cref="Freezer.TakeBack"/>).</summary>
    public bool TakeBackFromFreezer(string recipeId, int portions, FreezerPut put) =>
        Change(all => Freezer.TakeBack(all, recipeId, portions, put));

    /// <summary>
    /// Lets closed packs count as opened on <paramref name="day"/>, and the packs in <paramref name="fresher"/>
    /// that show a later day. True when one changed.
    /// </summary>
    public bool Open(IReadOnlyCollection<string> keys, DateOnly day, IReadOnlyCollection<string>? fresher = null)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return Change(all => [.. all.Select(p => (p.Opened is null && keys.Contains(p.Key)) || (p.Opened > day && fresher?.Contains(p.Key) == true)
            ? p with { Opened = day }
            : p)]);
    }

    /// <summary>Removes a used-up item. True when it was there.</summary>
    public bool UseUp(string? key) => Change(all => Pantry.UseUp(all, key ?? ""));

    /// <summary>
    /// The rows for the history. Setting them back brings no restock line: the list's own rows
    /// are set back in the same step.
    /// </summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<PantryItem>(
        "pantry", _gate, Load, p => p.Key, rows => _file.Save([.. rows]), shift: Pantry.TryShift);

    /// <summary>The staples and what is bought regularly.</summary>
    private IReadOnlyList<Staple> WithRegular(StapleStore store) => habits?.WithStaples(store.All()) ?? store.All();

    private bool Change(Func<IReadOnlyList<PantryItem>, IReadOnlyList<PantryItem>> change, Action<IReadOnlyList<Staple>>? restocked = null)
    {
        lock (_gate)
        {
            var before = Load();
            var after = change(before);
            if (after.Count == before.Count && after.Zip(before).All(p => ReferenceEquals(p.First, p.Second)))
            {
                return false;
            }

            _file.Save([.. after.TakeLast(MaxItems)]);
            if (staples is not null && list is not null)
            {
                // Same gate as the list (the household's), so the restock line lands with the change.
                var added = list.AddRestock(Restock.Due(WithRegular(staples), before, after));
                restocked?.Invoke(added);
            }

            return true;
        }
    }

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<PantryItem> Load() =>
        [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(PantryItem p) =>
        p is { Key.Length: > 0, Name.Length: > 0, Amounts: not null, Department: not null };
}
