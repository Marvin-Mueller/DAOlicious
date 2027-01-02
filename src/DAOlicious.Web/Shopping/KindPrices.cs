using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Shopping;

/// <summary>A shop where one kind of food (a department) mostly costs the household less.</summary>
/// <param name="Shop">The cheaper shop.</param>
/// <param name="Than">The shop it was compared with.</param>
/// <param name="Percent">How much lower its prices typically are (the median).</param>
/// <param name="Items">What was compared, the biggest difference first; negative where the item is dearer there.</param>
public sealed record KindPrice(Market Shop, Market Than, int Percent, IReadOnlyList<(string Name, int Percent)> Items);

/// <summary>
/// Where a kind of food is mostly cheaper (docs/plans/shopping-abroad.md, 2-4), from what the household itself
/// paid for the same items at both shops. It says something about items nobody compared yet; where a line has its
/// own two prices, its own arrow is the better answer. Pure, no I/O.
/// </summary>
public static class KindPrices
{
    /// <summary>Two items may both be on offer; a kind of food needs a few more.</summary>
    private const int MinItems = 3;

    /// <summary>Below this the difference is noise, as for a single item.</summary>
    private const decimal MinShare = 0.05m;

    /// <summary>The cheaper shop per department, for the departments that have one.</summary>
    /// <param name="here">Where the lines would be bought; null compares the household's shops with each other.</param>
    /// <param name="shops">The household's shops.</param>
    /// <param name="prices">Every price per item in one currency.</param>
    /// <param name="final">What prices mean in the end.</param>
    /// <param name="departmentOf">Department of an item's name.</param>
    public static IReadOnlyDictionary<string, KindPrice> For(
        Market? here, IReadOnlyList<Market> shops, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices,
        FinalPrices final, Func<string, string> departmentOf)
    {
        ArgumentNullException.ThrowIfNull(shops);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(departmentOf);

        // The department is looked up last: most items were only ever bought at one shop.
        var kinds = prices.Values
            .Select(paid => (paid[0].Name, At: shops
                .Select(s => (Shop: s, Price: paid.FirstOrDefault(p => ShoppingPriceStore.IsFrom(p, s.Name, MarketCountry.Currency(s)))))
                .Where(x => x.Price is not null).ToDictionary(x => x.Shop.Id, x => x.Price!, StringComparer.Ordinal)))
            .Where(i => i.At.Count > 1 && (here is null || i.At.ContainsKey(here.Id)))
            .GroupBy(i => departmentOf(i.Name), StringComparer.Ordinal)
            .Where(g => g.Key != ShoppingDepartments.Other);
        var result = new Dictionary<string, KindPrice>(StringComparer.Ordinal);
        foreach (var kind in kinds)
        {
            var items = kind.ToList();
            if ((here is null ? Cheapest(shops, items, final) : CheaperThan(here, shops, items, final)) is { } best)
            {
                result[kind.Key] = best;
            }
        }

        return result;
    }

    /// <summary>
    /// Whether the hint tells these lines anything: one is open that has no comparison of its own, is not bought at a
    /// usual shop, and may still be brought home duty-free from there.
    /// </summary>
    public static bool Helps(
        KindPrice kind, IEnumerable<ShoppingLine> lines, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices,
        IReadOnlyDictionary<string, ItemProduct> products, FinalPrices final)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(final);
        return lines.Any(l => !l.Done
            && !(products.TryGetValue(l.Key, out var product) && product.Market is not null)
            && !(prices.TryGetValue(ShoppingPriceStore.Key(l.Name), out var paid) && IsKnown(paid, kind.Shop) && IsKnown(paid, kind.Than))
            && (!final.IsAbroad(kind.Shop) || final.GroupOf(l) is not { } group || final.Fits(group, l, 0)));
    }

    private static bool IsKnown(IReadOnlyList<PaidPrice> paid, Market shop) =>
        paid.Any(p => ShoppingPriceStore.IsFrom(p, shop.Name, MarketCountry.Currency(shop)));

    private static KindPrice? CheaperThan(
        Market here, IEnumerable<Market> shops, List<(string Name, Dictionary<string, PaidPrice> At)> items, FinalPrices final) =>
        shops.Where(s => s.Id != here.Id).Select(s => Compare(s, here, items, final)).OfType<KindPrice>().MaxBy(k => k.Percent);

    /// <summary>The shop that undercuts another one and is undercut by none, with the smallest lead it has.</summary>
    private static KindPrice? Cheapest(
        IReadOnlyList<Market> shops, List<(string Name, Dictionary<string, PaidPrice> At)> items, FinalPrices final)
    {
        var leads = shops.SelectMany(a => shops.Where(b => b.Id != a.Id).Select(b => Compare(a, b, items, final))).OfType<KindPrice>().ToList();
        return leads.Where(k => leads.TrueForAll(o => o.Than.Id != k.Shop.Id)).MinBy(k => k.Percent);
    }

    private static KindPrice? Compare(
        Market there, Market here, List<(string Name, Dictionary<string, PaidPrice> At)> items, FinalPrices final)
    {
        var shares = items
            .Where(i => i.At.ContainsKey(there.Id) && i.At.ContainsKey(here.Id))
            .Select(i => (i.Name, Share: final.Share(i.At[there.Id], i.At[here.Id])))
            .Where(i => i.Share is not null)
            .Select(i => (i.Name, Share: i.Share!.Value))
            .OrderByDescending(i => i.Share)
            .ToList();
        if (shares.Count < MinItems || shares.Count(i => i.Share >= MinShare) * 3 < shares.Count * 2)
        {
            return null; // "mostly" is two of three
        }

        var median = (shares[(shares.Count - 1) / 2].Share + shares[shares.Count / 2].Share) / 2;
        return new KindPrice(there, here, Whole(median), [.. shares.Select(i => (i.Name, Whole(i.Share)))]);
    }

    private static int Whole(decimal share) => (int)Math.Round(share * 100);
}

/// <summary>The hints for the household's list, worked out once per request and shop. File reads only.</summary>
public sealed class KindPricesView(
    ShoppingListStore list, MarketStore markets, PriceBook prices, BorderView border, ShoppingProductStore products,
    OwnEntryDepartment departments, FeatureAreaStore areas)
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, KindPrice>> _kinds = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, string> _departments = [with(StringComparer.Ordinal)];
    private IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>>? _prices;
    private IReadOnlyDictionary<string, ItemProduct>? _products;

    /// <summary>The hint for a department of the list, or null.</summary>
    /// <param name="department">Department key.</param>
    /// <param name="lines">Its lines.</param>
    /// <param name="market">The shop they are listed under; null = wherever the trip is now.</param>
    public KindPrice? For(string department, IReadOnlyList<ShoppingLine> lines, Market? market)
    {
        var favourites = markets.Favourites();
        if (favourites.Count < 2 || !areas.Shows(FeatureArea.Budget))
        {
            return null;
        }

        var here = market ?? (ShoppingMarketEndpoints.TripMarkets(list, favourites) is [var stop, ..] ? stop : null);
        _prices ??= prices.ByItem();
        if (!_kinds.TryGetValue(here?.Id ?? "", out var kinds))
        {
            _kinds[here?.Id ?? ""] = kinds = KindPrices.For(here, favourites, _prices, border.Final, DepartmentOf);
        }

        return kinds.TryGetValue(department, out var kind) && KindPrices.Helps(kind, lines, _prices, _products ??= products.All(), border.Final) ? kind : null;
    }

    private string DepartmentOf(string name) =>
        _departments.TryGetValue(name, out var known) ? known : _departments[name] = departments.For(null, name);
}
