using DAOlicious.Data;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// Whether a trip across the border pays off (docs/features/shopping-abroad.md, stage 5): what the goods cost less than
/// the household last paid for them at home, against customs and the way there. From its own prices only, in
/// its own currency. Pure, no I/O.
/// </summary>
/// <param name="Saved">Less paid than at home, after the VAT that comes back; negative when it is dearer there.</param>
/// <param name="Customs">Duty above the allowances and home VAT above the value limit.</param>
/// <param name="Car">What the way costs by car; 0 when it is unknown or not driven.</param>
/// <param name="Km">There and back, estimated; null when no place at home is known.</param>
/// <param name="Compared">Items with a price on both sides.</param>
/// <param name="Items">Items bought abroad.</param>
public sealed record TripGain(decimal Saved, decimal Customs, decimal Car, int? Km, int Compared, int Items)
{
    /// <summary>One item says nothing about a trip.</summary>
    private const int MinCompared = 2;

    /// <summary>Roads are longer than the straight line; a usual factor for distances like these.</summary>
    private const double Detour = 1.3;

    private const double KmPerDegree = 111.2;

    /// <summary>What is left in the end, from whole amounts: the three it comes from are shown without cents and have to add up.</summary>
    public decimal Net => Whole(Saved) - Whole(Customs) - Whole(Car);

    /// <summary>An estimate has no cents.</summary>
    public static decimal Whole(decimal amount) => decimal.Round(amount, MidpointRounding.AwayFromZero);

    /// <summary>The estimate, or null while fewer than half of the items have a price on both sides.</summary>
    /// <param name="count">The trip.</param>
    /// <param name="final">What prices mean in the end.</param>
    /// <param name="prices">Every price per item in the household's currency.</param>
    /// <param name="favourites">The household's markets.</param>
    /// <param name="own">Turns an amount in the home country's currency into the household's.</param>
    /// <param name="byCar">The way is driven.</param>
    public static TripGain? Of(
        BorderCount count, FinalPrices final, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices,
        IReadOnlyList<Market> favourites, Func<decimal, decimal> own, bool byCar)
    {
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(final);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(favourites);
        ArgumentNullException.ThrowIfNull(own);
        var items = count.Bought.GroupBy(b => (b.Shop.Id, Key: ShoppingPriceStore.Key(b.Entry.Name))).ToList();
        var saved = items
            .Select(g => prices.TryGetValue(g.Key.Key, out var paid) ? SavedOn([.. g.Select(b => BorderCount.Sized(b.Entry))], g.First().Shop, paid, count, final) : null)
            .OfType<decimal>().ToList();
        if (saved.Count < MinCompared || saved.Count * 2 < items.Count)
        {
            return null;
        }

        var km = Way(count.Bought.Select(b => b.Shop), favourites.Where(m => !final.IsAbroad(m) && MarketCountry.Of(m) is not null));
        var car = byCar && km is { } driven && count.Rules.Car is { } rate ? own(driven * rate.PerKm) : 0;
        return new TripGain(saved.Sum(), own(CustomsOf(count)), car, km, saved.Count, items.Count);
    }

    private static decimal? SavedOn(
        List<ShoppingEntry> entries, Market shop, IReadOnlyList<PaidPrice> paid, BorderCount count, FinalPrices final)
    {
        if (paid.FirstOrDefault(p => ShoppingPriceStore.IsFrom(p, shop.Name, MarketCountry.Currency(shop))) is not { } there || final.IsOld(there))
        {
            return null;
        }

        // The cheapest shop at home is the honest comparison: nobody has to buy at the dearest one.
        var atHome = paid.Where(p => !final.IsAbroad(p) && !final.IsOld(p) && p.Pack?.Unit == there.Pack?.Unit)
            .Min(p => FinalPrices.Divisors(there.Pack, p.Pack) is { } per ? p.Amount / per.Here * per.There : null);
        if (atHome is not { } here)
        {
            return null;
        }

        var refunded = final.SlipAt(shop) is { } slip && count.Shops.Any(s => s.Id == shop.Id && s.Reached) ? slip.Vat : 0;
        var net = 100 / (100 + refunded);
        // As many packs as the trip's sum counts.
        var cost = ShoppingCost.Of(entries, new Dictionary<string, PaidPrice> { [there.Item] = there }).Sum;
        return cost / there.Amount * (here - (there.Amount * net));
    }

    /// <summary>In the home country's currency.</summary>
    private static decimal CustomsOf(BorderCount count)
    {
        var duty = count.Uses.Sum(u => u.Over * u.Group.Duty);
        return count.Value is { Zone: ValueZone.Declare } value
            ? duty + (value.Sum / (1 + ((count.Slip?.Vat ?? 0) / 100)) * count.Rules.Rate.Euro * count.Rules.Vat / 100)
            : duty;
    }

    /// <summary>To the farthest shop and back, from the middle of the shops at home: where the household lives is never asked.</summary>
    private static int? Way(IEnumerable<Market> shops, IEnumerable<Market> atHome)
    {
        var near = atHome.Where(OwnMarket.HasPlace).ToList();
        var far = shops.Where(OwnMarket.HasPlace).ToList();
        if (near.Count == 0 || far.Count == 0)
        {
            return null;
        }

        var (lat, lon) = (Middle(near.Select(m => m.Lat)), Middle(near.Select(m => m.Lon)));
        return (int)Math.Round(2 * Detour * far.Max(m => Distance(lat, lon, m)));
    }

    private static double Distance(double lat, double lon, Market market)
    {
        var x = (market.Lon - lon) * Math.Cos((lat + market.Lat) * Math.PI / 360);
        return Math.Sqrt((x * x) + Math.Pow(market.Lat - lat, 2)) * KmPerDegree;
    }

    /// <summary>The median, so that one shop near work does not move the home.</summary>
    private static double Middle(IEnumerable<double> values)
    {
        List<double> sorted = [.. values.Order()];
        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }
}
