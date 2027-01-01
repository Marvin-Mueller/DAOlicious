using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The product last bought for an item at a market.</summary>
/// <param name="Item">Merge key of the item (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Product">The product's name, from the scan or the receipt.</param>
/// <param name="Market">Name of the market; null = not known.</param>
/// <param name="Day">The day it was bought.</param>
/// <param name="Barcode">Barcode when it was scanned.</param>
/// <param name="Stopped">Somebody took the product away: nothing is learned here again.</param>
public sealed record BoughtProduct(string Item, string Product, string? Market, DateOnly Day, string? Barcode = null, bool Stopped = false);

/// <summary>
/// What was bought last per item and market, in <c>bought-products.json</c> in the household folder
/// (ADR 0027; also in the backup). The same product on two different days becomes the household's
/// product by itself (<see cref="ShoppingProductStore.LearnRepeated"/>,
/// docs/features/learned-market.md). Runtime path: file reads and writes only.
/// </summary>
public sealed class BoughtProductStore(HouseholdFolder household, ShoppingProductStore products)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "bought-products.json";

    /// <summary>Most entries (item and market) kept; the ones bought longest ago go first, a stop last.</summary>
    public const int MaxItems = 1000;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<BoughtProduct> _file = household.ListFile<BoughtProduct>(FileName);

    /// <summary>
    /// Notes that <paramref name="product"/> was bought for <paramref name="name"/> and learns it when
    /// it is the same as the time before. A receipt of the same day says nothing new after a scan, and
    /// a receipt older than the last purchase nothing at all. Returns true when it was learned.
    /// </summary>
    public bool Note(string? name, string? product, string? market, DateOnly day, DateTimeOffset at, string? barcode = null)
    {
        var item = ShoppingList.KeyOf(name ?? "");
        var bought = ShoppingProductStore.Shorten((product ?? "").Trim());
        if (item.Length is 0 or > ShoppingListStore.MaxNameLength || bought.Length == 0)
        {
            return false;
        }

        lock (_gate)
        {
            var all = Load();
            var last = all.Find(b => Is(b, item, market));
            // Taken away without a market, it stays away at every one; bought without one, it would come back everywhere.
            var stopped = all.Exists(b => b.Stopped && b.Item == item
                && (ShoppingPriceStore.SameMarket(b.Market, null) || ShoppingPriceStore.SameMarket(market, null) || Is(b, item, market)));
            if (stopped || last?.Day > day || (last?.Day == day && last.Barcode is not null && barcode is null))
            {
                return false;
            }

            _ = all.RemoveAll(b => Is(b, item, market));
            all.Add(new BoughtProduct(item, bought, market, day, barcode));
            Save(all);
            return last is not null && last.Day < day && Same(last, bought, barcode)
                && products.LearnRepeated(name, bought, market, at, barcode);
        }
    }

    /// <summary>The product was taken away by hand: it does not come back by itself.</summary>
    public void Stop(ItemProduct product)
    {
        ArgumentNullException.ThrowIfNull(product);
        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(b => Is(b, product.Item, product.Market));
            all.Add(new BoughtProduct(product.Item, product.Product, product.Market, DateOnly.FromDateTime(product.At.UtcDateTime), product.Barcode, Stopped: true));
            Save(all);
        }
    }

    /// <summary>The rows for the history: a receipt taken back is no purchase to learn from.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<BoughtProduct>(
        "bought", _gate, Load, b => b.Item + "\t" + (b.Market ?? "").Trim().ToUpperInvariant(), rows => Save([.. rows]))
    {
        IsQuiet = true,
    };

    private static bool Is(BoughtProduct bought, string item, string? market) =>
        bought.Item == item && ShoppingPriceStore.SameMarket(bought.Market, market);

    private static bool Same(BoughtProduct last, string product, string? barcode) =>
        last.Barcode is not null && barcode is not null
            ? last.Barcode == barcode
            : string.Equals(last.Product, product, StringComparison.OrdinalIgnoreCase);

    private void Save(List<BoughtProduct> all) => _file.Save([.. all.OrderByDescending(b => b.Stopped).ThenByDescending(b => b.Day).Take(MaxItems)]);

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<BoughtProduct> Load() => [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(BoughtProduct b) =>
        b is { Item.Length: > 0, Product.Length: > 0 and <= ShoppingProductStore.MaxProductLength };
}
