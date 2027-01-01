using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The product the household buys for an item, set by hand or learned.</summary>
/// <param name="Item">Merge key of the item name (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Product">The product as the household calls it ("Valflora laktosefrei 1 l").</param>
/// <param name="Market">Name of the market it is bought at; null = at any market.</param>
/// <param name="At">When it was set.</param>
/// <param name="Barcode">Barcode when the product was kept from a scan; null when typed.</param>
/// <param name="Learned">Bought twice in a row and kept by the app; anything set by hand goes before it.</param>
public sealed record ItemProduct(string Item, string Product, string? Market, DateTimeOffset At, string? Barcode = null, bool Learned = false);

/// <summary>
/// Which product the household buys per item and market, in <c>shopping-products.json</c> in the
/// household folder (ADR 0027; also in the backup and the export). Shared by the whole
/// household, kept across trips. The newest entry of an item also says where it is usually
/// bought. Pure display: a product never changes a verdict (no medical promise).
/// Runtime path: file reads and writes only.
/// </summary>
public sealed class ShoppingProductStore(HouseholdFolder household)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "shopping-products.json";

    /// <summary>Longest product name kept.</summary>
    public const int MaxProductLength = 80;

    /// <summary>Most entries (item and market) kept; the oldest go first.</summary>
    public const int MaxItems = 1000;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<ItemProduct> _file = household.ListFile<ItemProduct>(FileName);

    /// <summary>Told which entry it was when somebody takes a product away.</summary>
    public Action<ItemProduct>? Removed { get; init; }

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>
    /// The product to show per item (merge key). Without <paramref name="market"/> the newest
    /// (the usual one); with the trip's market the one for that market, else the one for any
    /// market, else the newest. Its <see cref="ItemProduct.Market"/> says where it is bought.
    /// </summary>
    public IReadOnlyDictionary<string, ItemProduct> All(string? market = null)
    {
        lock (_gate)
        {
            return PerItem.Pick(Load(), p => p.Item, g => Preferred(g, market));
        }
    }

    /// <summary>The product shown for an item name, or null.</summary>
    public static ItemProduct? For(IReadOnlyDictionary<string, ItemProduct> products, string? name) =>
        products is not null && products.TryGetValue(ShoppingList.KeyOf(name ?? ""), out var product) ? product : null;

    /// <summary>
    /// Id of the favourite market item <paramref name="key"/> (merge key) is usually bought at:
    /// the market of its newest product, matched by the market's current name (48b,
    /// docs/features/multi-market-trip.md point 2); null without one, when that market is not
    /// among <paramref name="favourites"/>, or when the item was learned at several markets: then none
    /// is the usual one.
    /// </summary>
    public string? UsualMarketId(string key, IReadOnlyList<Market> favourites)
    {
        ArgumentNullException.ThrowIfNull(favourites);
        return All().TryGetValue(key, out var product) && product.Market is { } name
            && !(product.Learned && LearnedElsewhere(product))
            ? favourites.FirstOrDefault(m => ShoppingPriceStore.SameMarket(m.Name, name))?.Id
            : null;
    }

    /// <summary>
    /// Sets the product of item <paramref name="name"/> at <paramref name="market"/> (null or
    /// empty = any market); an empty <paramref name="product"/> removes that entry. Overlong
    /// or empty names are ignored. <paramref name="barcode"/> comes from a scan and
    /// must be a valid barcode, else it is dropped. A learned product saved again unchanged stays
    /// a learned one: nobody chose anything. Returns true when something changed.
    /// </summary>
    public bool Set(string? name, string? product, string? market, DateTimeOffset at, string? barcode = null) =>
        Put(name, product, market, at, barcode, learned: null);

    /// <summary>"Keep as our product" on a scan: like <see cref="Set"/>, but always a choice by hand, also over a learned one.</summary>
    public void Keep(string name, string product, string? market, DateTimeOffset at, string barcode) =>
        _ = Put(name, product, market, at, barcode, learned: false);

    /// <summary>Moves an item's product to another market. Not a removal: the old market may teach one again.</summary>
    public void Move(ItemProduct product, string name, string market, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(product);
        lock (_gate)
        {
            _file.Save([.. Load().Where(p => !(p.Item == product.Item && ShoppingPriceStore.SameMarket(p.Market, product.Market)))]);
            _ = Put(name, product.Product, market, at, product.Barcode, learned: false);
        }
    }

    /// <param name="learned">null = as it was when the same product is saved again, else set by hand.</param>
    private bool Put(string? name, string? product, string? market, DateTimeOffset at, string? barcode, bool? learned)
    {
        var key = ShoppingList.KeyOf(name ?? "");
        if (key.Length is 0 or > ShoppingListStore.MaxNameLength)
        {
            return false;
        }

        var text = Clean(product);
        if (text.Length > MaxProductLength)
        {
            return false;
        }

        var where = string.IsNullOrWhiteSpace(market) ? null : Clean(market);
        lock (_gate)
        {
            var all = Load();
            // Saving the item sheet unchanged keeps the barcode a scan stored.
            var previous = all.FirstOrDefault(p => p.Item == key && ShoppingPriceStore.SameMarket(p.Market, where));
            var removed = all.RemoveAll(p => p.Item == key && ShoppingPriceStore.SameMarket(p.Market, where));
            if (text.Length == 0)
            {
                if (removed == 0)
                {
                    return false;
                }

                _file.Save(all);
                Removed?.Invoke(previous!);
                return true;
            }

            var code = Gtin.Normalise(barcode) ?? (previous is { } same && same.Product == text ? same.Barcode : null);
            all.Add(new ItemProduct(key, text, where, at, code, learned ?? (previous is { Learned: true } && previous.Product == text && previous.Barcode == code)));
            _file.Save([.. all.OrderByDescending(p => p.At).ThenBy(p => p.Item, StringComparer.Ordinal).Take(MaxItems)]);
            return true;
        }
    }

    /// <summary>
    /// Keeps a product the household confirmed on the receipt check: like
    /// <see cref="Set"/>, but never over a product set by hand before for that item at the same
    /// market or at any market; one the app learned gives way. Returns true when it was kept.
    /// </summary>
    public bool Learn(string? name, string? product, string? market, DateTimeOffset at)
    {
        var key = ShoppingList.KeyOf(name ?? "");
        var where = string.IsNullOrWhiteSpace(market) ? null : Clean(market);
        lock (_gate)
        {
            return Clean(product).Length > 0
                && !Load().Any(p => p.Item == key && !p.Learned && (p.Market is null || ShoppingPriceStore.SameMarket(p.Market, where)))
                && Put(name, product, market, at, barcode: null, learned: false);
        }
    }

    /// <summary>
    /// Keeps a product bought twice in a row (<see cref="BoughtProductStore"/>). Never over one set by
    /// hand for that item at the same market or at any market; a scanned product is not replaced by
    /// the printed name of a receipt. Returns true when it was kept.
    /// </summary>
    public bool LearnRepeated(string? name, string product, string? market, DateTimeOffset at, string? barcode)
    {
        ArgumentNullException.ThrowIfNull(product);
        var key = ShoppingList.KeyOf(name ?? "");
        lock (_gate)
        {
            var all = Load();
            var here = all.Find(p => p.Item == key && ShoppingPriceStore.SameMarket(p.Market, market));
            return here is not { Learned: false } && !all.Exists(p => p.Item == key && p is { Market: null, Learned: false })
                && here?.Product != product && (here?.Barcode is null || barcode is not null)
                && Put(name, product, market, at, barcode, learned: true);
        }
    }

    private bool LearnedElsewhere(ItemProduct product)
    {
        lock (_gate)
        {
            return Load().Exists(p => p.Item == product.Item && !ShoppingPriceStore.SameMarket(p.Market, product.Market));
        }
    }

    /// <summary>The rows for the history.</summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<ItemProduct>(
        "products", _gate, Load, p => p.Item + "\t" + (p.Market ?? "").Trim().ToUpperInvariant(),
        rows => _file.Save([.. rows.OrderByDescending(p => p.At).ThenBy(p => p.Item, StringComparer.Ordinal)]));

    /// <summary>
    /// A product name cut to <see cref="MaxProductLength"/> without splitting an emoji or other
    /// surrogate pair.
    /// </summary>
    public static string Shorten(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length <= MaxProductLength)
        {
            return name;
        }

        var end = char.IsHighSurrogate(name[MaxProductLength - 1]) ? MaxProductLength - 1 : MaxProductLength;
        return name[..end];
    }

    private static ItemProduct Preferred(IEnumerable<ItemProduct> products, string? market)
    {
        var newestFirst = products.OrderBy(p => p.Learned).ThenByDescending(p => p.At).ToList();
        if (string.IsNullOrWhiteSpace(market))
        {
            return newestFirst[0]; // no trip: the usual one, with where it is bought
        }

        return newestFirst.FirstOrDefault(p => ShoppingPriceStore.SameMarket(p.Market, market))
            ?? newestFirst.FirstOrDefault(p => p.Market is null)
            ?? newestFirst[0];
    }

    private static string Clean(string? text) =>
        string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>Filters again after Save: JsonListFile returns the saved items from its cache unfiltered.</summary>
    private List<ItemProduct> Load() =>
        [.. (_file.Load(IsValid) ?? []).Where(IsValid)];

    private static bool IsValid(ItemProduct p) =>
        p is { Item.Length: > 0, Product.Length: > 0 and <= MaxProductLength };
}
