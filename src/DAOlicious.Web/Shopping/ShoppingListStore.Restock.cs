using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>Restock lines (docs/features/restock.md point 3).</summary>
public sealed partial class ShoppingListStore
{
    /// <summary>
    /// Adds one restock line per due staple that has no open line yet (<see cref="Restock.Lines"/>).
    /// Returns the staples that got a line.
    /// </summary>
    public IReadOnlyList<Staple> AddRestock(IReadOnlyList<Staple> due)
    {
        ArgumentNullException.ThrowIfNull(due);
        if (due.Count == 0)
        {
            return [];
        }

        IReadOnlyList<ShoppingEntry> added = [];
        Change(all =>
        {
            added = Restock.Lines(due, all, StoreText.NewId);
            all.AddRange(added);
        });
        return [.. due.Where(s => added.Any(e => ShoppingList.KeyOf(e.Name) == s.Key))];
    }

    /// <summary>Takes the open restock lines of these items off the list again (cooking was undone).</summary>
    public void RemoveRestock(IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count > 0)
        {
            Change(all => all.RemoveAll(e => !e.Done && e.Batch == Restock.Batch && keys.Contains(ShoppingList.KeyOf(e.Name))));
        }
    }
}
