using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>The list's rows for the history (docs/features/history.md).</summary>
public sealed partial class ShoppingListStore
{
    /// <summary>
    /// Another aisle, market or cooking day leaves a line the same: undo may still take it back.
    /// A tick does not: somebody has it in the cart.
    /// </summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ShoppingEntry>(
        "list", _gate, Load, e => e.Id,
        rows => ChangeStored(all =>
        {
            all.Clear();
            all.AddRange(rows);
        }),
        same: (a, b) => a.Name == b.Name && a.Done == b.Done && a.Amount == b.Amount && a.Unit == b.Unit && a.LeftOut == b.LeftOut);
}
