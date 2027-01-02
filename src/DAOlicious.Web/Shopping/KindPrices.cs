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
/// Where a kind of food is mostly cheaper (docs/features/shopping-abroad.md, 2-4), from what the household itself
/// paid for the same items at both shops. It says something about items nobody compared yet; where a line has its
/// own two prices, its own arrow is the better answer. Pure, no I/O.
/// </summary>
public static class KindPrices
{
    /// <summary>Two items may both be on offer; a kind of food needs a few more.</summary>
    private const int MinItems = 3;

    /// <summary>Below this the difference is noise, as for a single item.</summary>
    private const decimal MinShare = 0.05m;

    /// <summary>Every pair of shops of which one is mostly cheaper, per department.</summary>
    /// <param name="shops">The household's shops.</param>
    /// <param name="prices">Every price per item in one currency.</param>
    /// <param name="final">What prices mean in the end.</param>
    /// <param name="departmentOf">Department of an item's name.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<KindPrice>> Compare(
        IReadOnlyList<Market> shops, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices,
        FinalPrices final, Func<string, string> departmentOf)
    {
        ArgumentNullException.ThrowIfNull(shops);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(departmentOf);

        // The department is looked up last: most items were only ever bought at one shop.
        return prices.Values
            .Select(paid => (paid[0].Name, At: shops.Select(s => (Shop: s, Price: PriceAt(paid, s)))
                .Where(x => x.Price is not null).ToDictionary(x => x.Shop.Id, x => x.Price!, StringComparer.Ordinal)))
            .Where(i => i.At.Count > 1)
            .GroupBy(i => departmentOf(i.Name), StringComparer.Ordinal)
            .Where(g => g.Key != ShoppingDepartments.Other)
            .ToDictionary(g => g.Key, g => Pairs(shops, [.. g], final), StringComparer.Ordinal);
    }

    /// <summary>
    /// The shop worth naming for these lines, or null. Only for lines it tells something: open, without a usual shop and
    /// without two comparable prices of their own; a shop abroad only while one of them may still come home duty-free.
    /// </summary>
    /// <param name="pairs">The department's pairs (<see cref="Compare(IReadOnlyList{Market}, IReadOnlyDictionary{string, IReadOnlyList{PaidPrice}}, FinalPrices, Func{string, string})"/>).</param>
    /// <param name="here">Where the lines would be bought; null = not decided yet.</param>
    /// <param name="lines">The department's lines bought there.</param>
    /// <param name="prices">Every price per item in one currency.</param>
    /// <param name="usual">Id of the shop an item is usually bought at, by its merge key.</param>
    /// <param name="final">What prices mean in the end.</param>
    public static KindPrice? Best(
        IReadOnlyList<KindPrice> pairs, Market? here, IEnumerable<ShoppingLine> lines,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, Func<string, string?> usual, FinalPrices final)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(usual);
        ArgumentNullException.ThrowIfNull(final);
        var open = lines.Where(l => !l.Done && usual(l.Key) is null).ToList();
        var possible = pairs.Where(p => open.Exists(l => final.HasRoom(l, p.Shop))).ToList();
        // Undecided: a shop that no other possible one undercuts, with the smallest lead it has.
        var candidates = here is null
            ? possible.Where(p => possible.TrueForAll(o => o.Than.Id != p.Shop.Id)).OrderBy(p => p.Percent).DistinctBy(p => p.Shop.Id)
            : possible.Where(p => p.Than.Id == here.Id);
        return candidates.OrderByDescending(p => p.Percent)
            .FirstOrDefault(p => open.Exists(l => final.HasRoom(l, p.Shop) && !IsAnswered(l, p, prices, final)));
    }

    /// <summary>The line's own two prices say it already: its arrow, or that there is none.</summary>
    private static bool IsAnswered(
        ShoppingLine line, KindPrice pair, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, FinalPrices final) =>
        prices.TryGetValue(ShoppingPriceStore.Key(line.Name), out var paid)
        && PriceAt(paid, pair.Shop) is { } there && PriceAt(paid, pair.Than) is { } here
        && final.Share(there, here) is not null;

    private static PaidPrice? PriceAt(IReadOnlyList<PaidPrice> paid, Market shop) =>
        paid.FirstOrDefault(p => ShoppingPriceStore.IsFrom(p, shop.Name, MarketCountry.Currency(shop)));

    private static IReadOnlyList<KindPrice> Pairs(
        IReadOnlyList<Market> shops, List<(string Name, Dictionary<string, PaidPrice> At)> items, FinalPrices final) =>
        [.. shops.SelectMany(a => shops.Where(b => b.Id != a.Id).Select(b => Compare(a, b, items, final))).OfType<KindPrice>()];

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

/// <summary>The hints for the household's list; the shops are compared once per request. File reads only.</summary>
public sealed class KindPricesView(
    ShoppingListStore list, MarketStore markets, PriceBook prices, BorderView border, ShoppingProductStore products,
    OwnEntryDepartment departments, FeatureAreaStore areas)
{
    private (IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> Prices, IReadOnlyDictionary<string, IReadOnlyList<KindPrice>> Pairs)? _compared;

    /// <summary>The hint for a department of the list, or null.</summary>
    /// <param name="department">Department key.</param>
    /// <param name="lines">Its lines.</param>
    public KindPrice? For(string department, IReadOnlyList<ShoppingLine> lines)
    {
        var favourites = markets.Favourites();
        if (favourites.Count < 2 || !areas.Shows(FeatureArea.Budget))
        {
            return null;
        }

        if (_compared is not { } compared)
        {
            var all = prices.ByItem();
            _compared = compared = (all, KindPrices.Compare(favourites, all, border.Final, name => departments.For(null, name)));
        }

        // A line planned for a shop is compared with that one, the others with wherever the trip is now, if there is one.
        var now = ShoppingMarketEndpoints.TripMarkets(list, favourites) is [var stop, ..] ? stop : null;
        return compared.Pairs.TryGetValue(department, out var pairs) && pairs.Count > 0
            ? lines.GroupBy(l => favourites.FirstOrDefault(m => m.Id == l.MarketId) ?? now)
                .OrderBy(g => g.Key == now ? 0 : 1)
                .Select(g => KindPrices.Best(pairs, g.Key, g, compared.Prices, key => products.UsualMarketId(key, favourites), border.Final))
                .FirstOrDefault(k => k is not null)
            : null;
    }
}
