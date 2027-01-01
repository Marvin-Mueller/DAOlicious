using System.Globalization;

namespace DAOlicious.Data;

/// <summary>
/// The <see cref="ShoppingEntry.Batch"/> of a line that stocks up: it carries how many usual purchases
/// it stands for, so that the household's rhythm counts it as that many.
/// </summary>
public static class StockBatch
{
    private const string Prefix = "stock:";

    /// <summary>The batch for that many packs.</summary>
    public static string Of(int packs) => Prefix + packs.ToString(CultureInfo.InvariantCulture);

    /// <summary>The packs of an entry; 1 for every other one.</summary>
    public static int Packs(ShoppingEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Batch is { } batch && batch.StartsWith(Prefix, StringComparison.Ordinal)
            && int.TryParse(batch.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var packs) && packs > 0
            ? packs
            : 1;
    }
}
