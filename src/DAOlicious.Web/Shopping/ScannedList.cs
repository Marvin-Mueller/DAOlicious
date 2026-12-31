using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Shopping;

/// <summary>Puts a list nobody has to check on the household's own, as one step of the history (docs/features/scan.md).</summary>
public static class ScannedList
{
    /// <summary>Adds what is not on the list yet; null when that is nothing.</summary>
    /// <param name="household">Whose list.</param>
    /// <param name="departments">Finds the department of a line.</param>
    /// <param name="lines">The lines as they were read.</param>
    /// <param name="now">Now.</param>
    /// <param name="by">Name of the account that scanned.</param>
    /// <param name="scan">The scan: its further pages join the same entry.</param>
    public static HistoryEntry? Add(
        HouseholdStores household, OwnEntryDepartment departments, IEnumerable<string> lines, DateTimeOffset now, string? by, string? scan = null)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(departments);
        // Before the household's lock: a guess may read the recipe DB.
        var items = ListText.Names(lines).Select(n => (Name: n, Department: (string?)departments.For(chosen: null, n))).ToList();
        return household.Record(
            HistorySource.Scan,
            now,
            () =>
            {
                var known = household.ShoppingList.GetAll().Where(static e => !e.Done).Select(static e => ListText.FoodKey(e.Name)).ToHashSet(StringComparer.Ordinal);
                household.ShoppingList.AddOwn([.. items.Where(i => !known.Contains(ListText.FoodKey(i.Name)))], by);
            },
            by,
            group: scan is null ? null : () => Import.StockPutAway.GroupOf(scan));
    }
}
