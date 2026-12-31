using DAOlicious.Data;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// What a market's part of the list will come to (48d, docs/features/multi-market-trip.md point 8):
/// the household's last paid prices of its open lines, that market's own first. No shop data.
/// </summary>
public static class SectionCost
{
    /// <summary>Sum of the known prices of the section's open lines, how many have one, how many lines count.</summary>
    /// <param name="prices">The household's prices in its own currency, this market's first (<c>PriceBook.Counted</c>).</param>
    /// <param name="section">One market's section of the list.</param>
    /// <param name="market">The market's name (prices are noted by name), null for lines bought anywhere.</param>
    /// <param name="money">What is paid with there, when known.</param>
    public static (decimal Sum, int Known, int Items) Of(IReadOnlyDictionary<string, PaidPrice> prices, ShoppingSection section, string? market, string? money = null)
    {
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(section);
        var (sum, known, items, _) = ShoppingPriceStore.Total(prices, section.Lines.Where(l => !l.Done).Select(l => l.Name), market, money);
        return (sum, known, items);
    }

    /// <summary>The costs of several sections added up.</summary>
    public static (decimal Sum, int Known, int Items) Add(IEnumerable<(decimal Sum, int Known, int Items)> parts) =>
        (parts ?? []).Aggregate((Sum: 0m, Known: 0, Items: 0), (a, b) => (a.Sum + b.Sum, a.Known + b.Known, a.Items + b.Items));
}
