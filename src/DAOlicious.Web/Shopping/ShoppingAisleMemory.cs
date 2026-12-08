using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>A department the household chose for an item by hand.</summary>
/// <param name="Item">Merge key of the item name (<see cref="ShoppingList.KeyOf"/>), one entry per item.</param>
/// <param name="Department">Department key from <see cref="ShoppingDepartments.Order"/>, "other" included.</param>
/// <param name="At">When it was chosen.</param>
public sealed record RememberedAisle(string Item, string Department, DateTimeOffset At);

/// <summary>
/// Where the household sorts its own items, in <c>shopping-aisles.json</c> next to the
/// profiles (also in the backup and the export): learnt when a line is moved to another
/// department or a department is picked when adding it, used the next time the same item is
/// added with "automatic" before the guess from the recipe DB. Kept across trips. All changes
/// are serialised under the household's gate (ADR 0027). Runtime path: file reads and writes only.
/// </summary>
public sealed class ShoppingAisleMemory(HouseholdFolder household)
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "shopping-aisles.json";

    /// <summary>Most items kept; the oldest go first.</summary>
    public const int MaxItems = 500;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<RememberedAisle> _file = household.ListFile<RememberedAisle>(FileName);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The department chosen last for <paramref name="name"/>, or null.</summary>
    public string? For(string? name)
    {
        var key = Key(name);
        if (key.Length == 0)
        {
            return null;
        }

        lock (_gate)
        {
            return Load().FirstOrDefault(a => a.Item == key)?.Department;
        }
    }

    /// <summary>
    /// Remembers <paramref name="department"/> for the item <paramref name="name"/> (a name or
    /// its merge key). Unknown departments, empty and overlong names are ignored. Choosing the
    /// same department again refreshes the entry, so items in regular use are evicted last.
    /// </summary>
    public void Remember(string? name, string? department, DateTimeOffset at)
    {
        var key = Key(name);
        if (key.Length == 0 || key.Length > ShoppingListStore.MaxNameLength
            || department is null || !ShoppingDepartments.Order.Contains(department, StringComparer.Ordinal))
        {
            return;
        }

        lock (_gate)
        {
            var all = Load();
            if (all.FirstOrDefault(a => a.Item == key) is { } known && known.Department == department && known.At >= at)
            {
                return;
            }

            _ = all.RemoveAll(a => a.Item == key);
            all.Add(new RememberedAisle(key, department, at));
            _file.Save([.. all.OrderByDescending(a => a.At).ThenBy(a => a.Item, StringComparer.Ordinal).Take(MaxItems)]);
        }
    }

    /// <summary>
    /// Forgets the department remembered for <paramref name="name"/> (a name or its merge key),
    /// so the next automatic add guesses again. True when there was one.
    /// </summary>
    public bool Forget(string? name)
    {
        var key = Key(name);
        if (key.Length == 0)
        {
            return false;
        }

        lock (_gate)
        {
            var all = Load();
            if (all.RemoveAll(a => a.Item == key) == 0)
            {
                return false;
            }

            _file.Save(all);
            return true;
        }
    }

    /// <summary>Every remembered item (merge key -> department), read once for a page render.</summary>
    public IReadOnlyDictionary<string, string> Snapshot()
    {
        lock (_gate)
        {
            return Load().ToDictionary(a => a.Item, a => a.Department, StringComparer.Ordinal);
        }
    }

    private static string Key(string? name) => ShoppingList.KeyOf(name ?? "");

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<RememberedAisle> Load() =>
        [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(RememberedAisle a) =>
        a is { Item.Length: > 0, Department.Length: > 0 }
        && ShoppingDepartments.Order.Contains(a.Department, StringComparer.Ordinal);
}
