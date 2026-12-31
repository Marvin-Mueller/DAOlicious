using System.Text.Json;
using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>What leaves the list as bought, and its rows for the history (docs/features/history.md).</summary>
public sealed partial class ShoppingListStore
{
    /// <summary>The entries a history entry took off the list.</summary>
    internal static IEnumerable<ShoppingEntry> TakenBy(History.HistoryEntry entry) =>
        entry.Changes.Where(c => c is { Store: RowsName, After: null }).Select(c => c.Before?.Deserialize<ShoppingEntry>(JsonSerializerOptions.Web)).OfType<ShoppingEntry>();

    /// <summary>Removes all ticked-off entries.</summary>
    public void RemoveDone() => _ = TakeDone();

    /// <summary>Removes all ticked-off entries and returns them (to put them away, docs/features/pantry.md).</summary>
    public IReadOnlyList<ShoppingEntry> TakeDone() => TakeDone(_ => true);

    private List<ShoppingEntry> TakeDone(Func<ShoppingEntry, bool> which)
    {
        List<ShoppingEntry> taken = [];
        Change(all =>
        {
            taken = [.. all.Where(e => e.Done && which(e))];
            _ = all.RemoveAll(taken.Contains);
        });
        return taken;
    }

    /// <summary>Removes these entries, as long as they are still ticked off, and returns them (<see cref="TripPutAway"/>).</summary>
    public IReadOnlyList<ShoppingEntry> Take(IReadOnlyCollection<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var ids = entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        return TakeDone(e => ids.Contains(e.Id));
    }

    private const string RowsName = "list";

    /// <summary>
    /// Another aisle, market or cooking day leaves a line the same: undo may still take it back.
    /// A tick does not: somebody has it in the cart.
    /// </summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ShoppingEntry>(
        RowsName, _gate, Load, e => e.Id,
        rows => ChangeStored(all =>
        {
            all.Clear();
            all.AddRange(rows);
        }),
        same: (a, b) => a.Name == b.Name && a.Done == b.Done && a.Amount == b.Amount && a.Unit == b.Unit && a.LeftOut == b.LeftOut,
        twice: IsTwice);

    /// <summary>
    /// Bringing back an open line of something that came onto the list again meanwhile would have it
    /// bought twice. A recipe counts per origin, as in <see cref="SetRecipe(string, IReadOnlyList{ShoppingEntry}, string)"/>.
    /// </summary>
    private static bool IsTwice(ShoppingEntry back, IEnumerable<ShoppingEntry> others) => !back.Done && others.Any(e =>
        back.RecipeId is null
            ? e is { RecipeId: null, Done: false } && ShoppingList.KeyOf(e.Name) == ShoppingList.KeyOf(back.Name)
            : e.RecipeId == back.RecipeId && (e.Batch is null || e.Batch == back.Batch));
}
