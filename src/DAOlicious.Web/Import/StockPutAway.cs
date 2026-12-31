using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Import;

/// <summary>Puts what a walk along the shelves found into the pantry, as one entry of the history (docs/features/scan.md).</summary>
public static class StockPutAway
{
    /// <summary>A reading and a barcode's lookup can end at the same time.</summary>
    private static readonly Lock Gate = new();

    /// <summary>The history entry everything from one scan joins.</summary>
    public static string GroupOf(string scan) => "scan:" + scan;

    /// <summary>
    /// Puts away what is certain and was not put away before; null when that is nothing. What
    /// somebody took back meanwhile stays out, however often the walk is read again.
    /// </summary>
    public static HistoryEntry? Sure(string id, DraftStore drafts, StockList stock, HouseholdStores household, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(stock);
        lock (Gate)
        {
            return drafts.IsStock(id) && stock.Of(id, drafts).Where(static l => l is { Sure: true, IsOpen: true }).ToList() is { Count: > 0 } sure
                ? Take(id, sure, drafts, household, now, today)
                : null;
        }
    }

    /// <summary>Puts lines of the walk away; null when all of them are at home already.</summary>
    public static HistoryEntry? Take(string id, IReadOnlyList<StockLine> lines, DraftStore drafts, HouseholdStores household, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(household);
        var entry = household.Record(
            HistorySource.Scan, now, () => household.Pantry.TakeStock([.. lines.Select(static l => l.Food)], today), drafts.ScannedBy(id), group: () => GroupOf(id));
        drafts.AddStockTaken(id, lines.Select(static l => ShoppingList.KeyOf(l.Food.Name)));
        if (entry is not null)
        {
            drafts.SetAddedFrom(id, entry.Id);
        }

        return entry;
    }
}
