using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// One receipt text the household assigned to a list item by hand ("M-Budget Drink UHT" is
/// "Milch"), so the next receipt from the same chain matches it on its own.
/// </summary>
/// <param name="Text">The receipt line as <see cref="ReceiptMatch.AliasKey"/> folds it (words only, no sizes or prices).</param>
/// <param name="Item">The list item name it stands for, as typed on the list.</param>
/// <param name="At">When it was last confirmed.</param>
public sealed record ReceiptAlias(string Text, string Item, DateTimeOffset At);

/// <summary>
/// The household's alias memory in <c>receipt-aliases.json</c> next to the paid prices (also in
/// the backup and the export, ADR 0027). Holds no receipt, only the folded words of a line and
/// the item it was assigned to. Runtime path: file reads and writes only.
/// </summary>
public sealed class ReceiptAliasStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "receipt-aliases.json";

    /// <summary>Most aliases kept; the oldest go first.</summary>
    public const int MaxItems = 500;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<ReceiptAlias> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Item name per alias key, for <see cref="ReceiptMatch.Match"/>.</summary>
    public IReadOnlyDictionary<string, string> All()
    {
        lock (_gate)
        {
            return Load().ToDictionary(a => a.Text, a => a.Item, StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// Remembers each receipt line for its item; a newer assignment of the same text replaces the
    /// older one. Lines whose text folds to nothing, or empty or too long items, are skipped.
    /// Returns how many were remembered.
    /// </summary>
    public int Remember(IEnumerable<(string? Text, string? Item)> assigned, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(assigned);
        List<ReceiptAlias> fresh = [.. assigned
            .Select(a => (Key: ReceiptMatch.AliasKey(a.Text), Item: a.Item?.Trim() ?? ""))
            .Where(a => a.Key.Length > 0 && a.Item.Length > 0 && a.Item.Length <= ShoppingListStore.MaxNameLength)
            .GroupBy(a => a.Key, StringComparer.Ordinal)
            .Select(g => new ReceiptAlias(g.Key, g.Last().Item, at))];
        if (fresh.Count == 0)
        {
            return 0;
        }

        lock (_gate)
        {
            var kept = Load().Where(old => !fresh.Any(a => a.Text == old.Text));
            _file.Save([.. fresh.Concat(kept).OrderByDescending(a => a.At).ThenBy(a => a.Text, StringComparer.Ordinal).Take(MaxItems)]);
        }

        return fresh.Count;
    }

    /// <summary>The rows for the history: a wrongly assigned line must not come back with the next receipt.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ReceiptAlias>(
        "aliases", _gate, Load, a => a.Text,
        rows => _file.Save([.. rows.OrderByDescending(a => a.At).ThenBy(a => a.Text, StringComparer.Ordinal)]));

    private List<ReceiptAlias> Load() =>
        [.. _file.Load(a => a is { Text.Length: > 0, Item.Length: > 0 }) ?? []];
}
