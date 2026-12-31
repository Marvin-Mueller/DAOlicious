using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// The household's staples ("Immer im Haus", docs/features/restock.md point 1) in
/// <c>staples.json</c> in the household folder (ADR 0027; in the backup and the export). One row
/// per item key; the rules are pure (<see cref="Restock"/>). Changes run under the household's gate.
/// </summary>
public sealed class StapleStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "staples.json";

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<Staple> _file = household.ListFile<Staple>(FileName);

    /// <summary>Told the key of an item whose mark was taken off.</summary>
    public Action<string>? Unmarked { get; init; }

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>All staples, in stored order.</summary>
    public IReadOnlyList<Staple> All()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>
    /// Marks an item as staple (with an optional threshold) or not; empty or overlong names and
    /// thresholds outside the pantry's limits are ignored. True when something changed.
    /// </summary>
    public bool Set(string? name, string? department, bool on, double? below = null, string? unit = null)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length is 0 or > ShoppingListStore.MaxNameLength
            || below is < 0 or > PantryStore.MaxAmount
            || (unit ?? "").Trim().Length > PantryStore.MaxUnitLength)
        {
            return false;
        }

        var threshold = below is > 0 ? new PantryAmount(below.Value, string.IsNullOrWhiteSpace(unit) ? null : unit.Trim()) : null;
        var staple = new Staple(ShoppingList.KeyOf(clean), clean, ShoppingDepartments.Normalize(department ?? ""), threshold);
        lock (_gate)
        {
            var before = Load();
            var after = Restock.Set(before, staple, on);
            if (ReferenceEquals(after, before) || after.SequenceEqual(before))
            {
                return false;
            }

            _file.Save([.. after]);
            if (!on)
            {
                Unmarked?.Invoke(staple.Key);
            }

            return true;
        }
    }

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<Staple> Load() =>
        [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(Staple s) =>
        s is { Key.Length: > 0, Name.Length: > 0, Department: not null };
}
