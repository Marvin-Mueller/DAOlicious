using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>What the customs field of a scanned export slip shows.</summary>
public enum PaperStamp
{
    /// <summary>Hard to tell: the person is asked.</summary>
    Unsure = 0,

    /// <summary>The field is empty.</summary>
    Open = 1,

    /// <summary>The stamp is there.</summary>
    Stamped = 2,
}

/// <summary>Finds the slip a scanned form belongs to, by what is printed on it: shop, day and amount.</summary>
public static class PaperSlip
{
    /// <summary>
    /// The slips the paper can be. <c>Sure</c> only when one slip has its amount and nothing printed speaks against
    /// it; else the person picks among those with the same amount or day.
    /// </summary>
    public static (ExportSlip? Sure, IReadOnlyList<ExportSlip> Likely) Find(
        IEnumerable<ExportSlip> slips, IReadOnlyList<Market> markets, ReceiptReading paper)
    {
        ArgumentNullException.ThrowIfNull(slips);
        ArgumentNullException.ThrowIfNull(markets);
        ArgumentNullException.ThrowIfNull(paper);
        var shop = slips.Where(s => s is { Earns: true, RedeemedAt: null } && IsOf(s, markets, paper.Chain)).ToList();
        var exact = shop.FindAll(s => s.Amount == paper.Total && (paper.Date is null || paper.Date == s.Day));
        // Of two alike, the one that still misses its stamp.
        var open = exact.FindAll(s => s.StampedAt is null);
        return (open, exact) switch
        {
            ([var only], _) => (only, [only]),
            ([], [var only]) => (only, [only]),
            _ when exact.Count > 0 => (null, exact),
            _ => (null, shop.FindAll(s => s.Amount == paper.Total || s.Day == paper.Date)),
        };
    }

    private static bool IsOf(ExportSlip slip, IReadOnlyList<Market> markets, string? chain) =>
        string.IsNullOrEmpty(chain)
        || (markets.FirstOrDefault(m => m.Id == slip.MarketId)?.Chain is { Length: > 0 } known
            ? known == chain
            : slip.Market.Contains(chain, StringComparison.OrdinalIgnoreCase));
}
