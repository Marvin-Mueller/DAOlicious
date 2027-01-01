using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Import;

/// <summary>Puts what a walk along the shelves found into the pantry, as one entry of the history (docs/features/scan.md).</summary>
public static class StockPutAway
{
    /// <summary>A reading and a barcode's lookup can end at the same time.</summary>
    private static readonly Lock Gate = new();

    private const string GroupStart = "walk:";

    /// <summary>The history entry everything from one walk joins; what else came of the scan has its own.</summary>
    public static string GroupOf(string scan) => GroupStart + scan;

    /// <summary>The walk behind a history entry, or null for any other entry.</summary>
    public static string? WalkOf(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Group is { } group && group.StartsWith(GroupStart, StringComparison.Ordinal) ? group[GroupStart.Length..] : null;
    }

    /// <summary>
    /// Puts away what is certain and was not put away before; null when that is nothing. What
    /// somebody took back meanwhile stays out, however often the walk is read again, and so does what
    /// was at home when the walk saw it and is used up by now.
    /// </summary>
    public static HistoryEntry? Sure(string id, DraftStore drafts, StockList stock, HouseholdStores household, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(stock);
        lock (Gate)
        {
            if (!drafts.IsStock(id))
            {
                return null;
            }

            var lines = stock.Of(id, drafts);
            drafts.AddStockTaken(id, lines.Where(static l => l is { AtHome: true, Taken: false }).Select(KeyOf));
            return lines.Where(static l => l is { Sure: true, IsOpen: true }).ToList() is { Count: > 0 } sure ? Take(id, sure, drafts, household, now, today) : null;
        }
    }

    /// <summary>The walk was none: what it put away comes back, also from a reading that ended just now.</summary>
    public static void TakeBack(string id, DraftStore drafts, HistoryUndo history)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(history);
        lock (Gate)
        {
            var undone = history.UndoGroup(GroupOf(id));
            drafts.ForgetWalk(id, undone);
        }
    }

    private static string KeyOf(StockLine line) => ShoppingList.KeyOf(line.Food.Name);

    /// <summary>Puts lines of the walk away; null when all of them are at home already.</summary>
    public static HistoryEntry? Take(string id, IReadOnlyList<StockLine> lines, DraftStore drafts, HouseholdStores household, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(household);
        var entry = household.Record(
            HistorySource.Scan, now, () => household.Pantry.TakeStock([.. lines.Select(static l => l.Food)], today), drafts.ScannedBy(id), group: () => GroupOf(id));
        drafts.AddStockTaken(id, lines.Select(KeyOf));
        if (entry is not null)
        {
            drafts.SetAddedFrom(id, entry.Id);
        }

        return entry;
    }
}
