using DAOlicious.Data;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>A price that is lower somewhere else, after everything the border adds or gives back.</summary>
/// <param name="There">Final price at the cheaper market, in the household's currency.</param>
/// <param name="Here">Final price at the other one.</param>
/// <param name="Unit">What both are for when the packs differ (<see cref="PackSize.Grams"/> = a kilogram,
/// <see cref="PackSize.Millilitres"/> = a litre, <see cref="PackSize.Pieces"/> = one); null = the pack.</param>
/// <param name="Refund">The cheaper one is without the VAT the export slip brings back.</param>
/// <param name="HomeVat">The cheaper one is with the home VAT due above the value limit.</param>
public sealed record PriceGap(decimal There, decimal Here, string? Unit, bool Refund, bool HomeVat = false)
{
    /// <summary>The final price is not the one that was paid, so it has to be named beside the percentage.</summary>
    public bool Differs => Unit is not null || Refund || HomeVat;

    /// <summary>How much lower, in whole percent.</summary>
    public int Percent => (int)Math.Round((1 - (There / Here)) * 100);
}

/// <summary>
/// What a paid price means in the end: abroad without the VAT that comes back, but only while that shop's
/// receipt is high enough, and with the home VAT once the value limit is exceeded. Compares the
/// household's own prices only. Pure, no I/O.
/// </summary>
/// <param name="home">The household's country, or null when unsure: then prices count as they are.</param>
/// <param name="favourites">The household's markets.</param>
/// <param name="count">The trip across the border so far; null when nothing is bought abroad.</param>
/// <param name="party">Who comes along.</param>
/// <param name="today">Today: old prices say nothing any more.</param>
/// <param name="rate">The newest exchange rate; null = the one of the rules.</param>
public sealed class FinalPrices(
    string? home, IReadOnlyList<Market> favourites, BorderCount? count, BorderParty party, DateOnly today, EuroRate? rate = null)
{
    /// <summary>After half a year a price is no basis for sending anyone to another shop.</summary>
    private const int MaxAgeDays = 183;

    /// <summary>Smaller differences are noise: another branch, a week later.</summary>
    private const decimal MinShare = 0.05m, MinSaving = 0.20m;

    private readonly HomeRules? _rules = home is not null && BorderRules.Default.Homes.TryGetValue(home, out var stored)
        ? stored with { Rate = rate ?? stored.Rate }
        : null;

    /// <summary>The slip rule that prices of a shop on the list are counted with now, or null: its receipt is high enough.</summary>
    public ExportSlipRule? Refunding => favourites.Where(IsAbroad).Select(m => SlipAt(m) is { } slip && SumAt(m) > slip.Over ? slip : null).FirstOrDefault(s => s is not null);

    /// <summary>How far <paramref name="there"/> undercuts <paramref name="here"/>, or null when it does not, not enough, or nobody can tell.</summary>
    public PriceGap? Compare(PaidPrice there, PaidPrice here)
    {
        ArgumentNullException.ThrowIfNull(there);
        ArgumentNullException.ThrowIfNull(here);
        if (IsOld(there) || IsOld(here) || Divisors(there.Pack, here.Pack) is not { } per)
        {
            return null;
        }

        var (factor, refund, vat) = Factor(there);
        var low = there.Amount * factor / per.There;
        var high = here.Amount * Factor(here).Factor / per.Here;
        var share = 1 - (low / high);
        return share >= MinShare && share * here.Amount >= MinSaving ? new PriceGap(low, high, per.Unit, refund, vat) : null;
    }

    /// <summary>The part of the price saved at <paramref name="there"/>, however small, negative when it is dearer; null when nobody can tell.</summary>
    internal decimal? Share(PaidPrice there, PaidPrice here) =>
        IsOld(there) || IsOld(here) || Divisors(there.Pack, here.Pack) is not { } per
            ? null
            : 1 - (there.Amount * Factor(there).Factor / per.There / (here.Amount * Factor(here).Factor / per.Here));

    /// <summary>
    /// <see cref="Compare(PaidPrice, PaidPrice)"/> for a line of the list: null as well when the cheaper
    /// price is across the border and has no room there: duty would come on top, or the line would take
    /// the trip over the value limit and make the home VAT due on everything.
    /// </summary>
    public PriceGap? Compare(ShoppingLine line, PaidPrice there, PaidPrice here)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(there);
        return HasRoom(line, IsAbroad(there)) && (!IsAbroad(there) || StaysFree(MarketOf(there), CostOf(line, there) - PartOf(line))) ? Compare(there, here) : null;
    }

    /// <summary>Whether the line may come home duty-free from that shop; one planned abroad already is part of what is used.</summary>
    internal bool HasRoom(ShoppingLine line, Market shop) => HasRoom(line, IsAbroad(shop));

    private bool HasRoom(ShoppingLine line, bool abroad) =>
        !abroad || GroupOf(line) is not { } group || (count?.OpenAbroad.Contains(line.Key) == true ? FreeOf(group) >= 0 : Fits(group, line, 0));

    /// <summary>
    /// How far a price abroad undercuts every price the household still knows from home: one shop there that is
    /// as cheap makes carrying it over the border pointless. Null as well when nothing is known from home, or a pack
    /// there has no size to compare.
    /// </summary>
    internal PriceGap? AgainstHome(PaidPrice there, IEnumerable<PaidPrice> paid)
    {
        var gaps = paid.Where(p => !IsAbroad(p) && !IsOld(p))
            .Select(p => p.Pack is { } pack && pack.Unit == there.Pack?.Unit ? Compare(there, p) : null).ToList();
        return gaps.Contains(null) ? null : gaps.MinBy(g => g!.Percent);
    }

    /// <summary>Starts a round of suggestions, which together must respect the limits.</summary>
    public BorderRoom Room() => new(this);

    internal bool IsOld(PaidPrice price) => DateOnly.FromDateTime(price.At.UtcDateTime).AddDays(MaxAgeDays) < today;

    /// <summary>Equal or unknown packs compare as they are, different sizes per kilogram, litre or piece.</summary>
    internal static (decimal There, decimal Here, string? Unit)? Divisors(PackSize? there, PackSize? here) => (there, here) switch
    {
        (null, _) or (_, null) => (1, 1, null),
        var (a, b) when a == b => (1, 1, null),
        var (a, b) when a.Unit == b.Unit => (InBase(a), InBase(b), a.Unit),
        _ => null,
    };

    private static decimal InBase(PackSize pack) => pack.Unit == PackSize.Pieces ? pack.Amount : pack.Amount / 1000;

    private (decimal Factor, bool Refund, bool HomeVat) Factor(PaidPrice price)
    {
        if (MarketOf(price) is not { } market || !IsAbroad(market))
        {
            return (1, false, false);
        }

        // Without a rule for that country nothing is known to come back, but the home VAT is due all the same.
        var slip = SlipAt(market);
        var net = 1 / (1 + ((slip?.Vat ?? 0) / 100));
        var refund = SumAt(market) > slip?.Over;
        var declares = count?.Value?.Zone == ValueZone.Declare;
        return ((refund ? net : 1) + (declares ? net * _rules!.Vat / 100 : 0), refund, declares);
    }

    private Market? MarketOf(PaidPrice price) => favourites.FirstOrDefault(m => ShoppingPriceStore.IsFrom(price, m.Name, MarketCountry.Currency(m)));

    /// <summary>A shop that is no favourite any more still tells by its money which side it is on.</summary>
    internal bool IsAbroad(PaidPrice price) =>
        MarketOf(price) is { } market ? IsAbroad(market) : _rules is not null && price.Paid is { } paid && paid.Currency != _rules.Currency;

    internal bool IsAbroad(Market market) => _rules is not null && MarketCountry.Of(market) is { } country && country != home;

    internal ExportSlipRule? SlipAt(Market market) =>
        _rules is not null && MarketCountry.Of(market) is { } country && _rules.Slips.TryGetValue(country, out var slip) && slip.Holds(today) ? slip : null;

    internal decimal SumAt(Market market) => count?.Sums.GetValueOrDefault(market.Id) ?? 0;

    /// <summary>What is still to be bought there comes to.</summary>
    internal decimal OpenAt(Market market) => count?.Parts.Where(p => p.Key.Market == market.Id).Sum(p => p.Value) ?? 0;

    /// <summary>What the line adds to that market's sum now, all its packs together.</summary>
    internal decimal PartOf(Market market, ShoppingLine line) => count?.Parts.GetValueOrDefault((market.Id, line.Key)) ?? 0;

    /// <summary>What the line is in the trip's sum with already, wherever abroad it is planned.</summary>
    private decimal PartOf(ShoppingLine line) => count?.Parts.Where(p => p.Key.Line == line.Key).Sum(p => p.Value) ?? 0;

    /// <summary>The market a line was put to, also when it is no stop of this trip.</summary>
    internal Market? PlannedAt(ShoppingLine line) => favourites.FirstOrDefault(m => m.Id == line.MarketId);

    /// <summary>What the line costs at that price, in the money paid there, as many packs as it needs.</summary>
    internal static decimal CostOf(ShoppingLine line, PaidPrice price)
    {
        // An own line carries its amount in the name ("3 kg Reis"); a bare number counts pieces, as in BorderCount.
        List<PackSize?> sizes = string.IsNullOrWhiteSpace(line.Quantity)
            ? [LineSize.Of(line.Name)]
            : [.. line.Quantity.Split(" + ").Select(q => LineSize.Of(q) ?? PackSize.Parse(q + " " + PackSize.Pieces))];
        var needed = sizes[0] is { } first && sizes.TrueForAll(s => s?.Unit == first.Unit) ? new PackSize(sizes.Sum(s => s!.Amount), first.Unit) : null;
        return (price.Paid?.Amount ?? price.Amount) * ShoppingCost.Packs(price, needed);
    }

    /// <summary>
    /// Whether <paramref name="more"/> bought at a shop abroad keeps the trip within the value limit. Once it is
    /// exceeded the home VAT is already part of every price abroad, so it speaks against nothing any more.
    /// </summary>
    internal bool StaysFree(Market? market, decimal more)
    {
        var sum = count?.Value?.Sum ?? 0;
        var limit = count?.Value?.FreeUpTo ?? (_rules is null ? decimal.MaxValue : BorderCount.FreeUpTo(_rules, party, market is null ? null : SlipAt(market)));
        return more <= 0 || sum > limit || sum + more <= limit;
    }

    internal AllowanceGroup? GroupOf(ShoppingLine line) => _rules?.Groups.FirstOrDefault(g => g.Holds(line.Name, line.Department));

    /// <summary>Whether the line still fits beside <paramref name="taken"/>; without a weight as long as anything is free.</summary>
    internal bool Fits(AllowanceGroup group, ShoppingLine line, decimal taken) =>
        KilosOf(line) is { } kilos ? taken + kilos <= FreeOf(group) : taken < FreeOf(group);

    /// <summary>Kilograms or litres of the line; amounts in several units ("1 kg + 200 g") add up, without any null.</summary>
    internal static decimal? KilosOf(ShoppingLine line)
    {
        var sizes = line.Quantity.Split(" + ").Select(LineSize.Of).OfType<PackSize>().Where(s => s.Unit != PackSize.Pieces).ToList();
        if (sizes.Count == 0 && LineSize.Of(line.Name) is { Unit: not PackSize.Pieces } named)
        {
            sizes.Add(named);
        }

        return sizes.Count == 0 ? null : sizes.Sum(s => s.Amount) / 1000;
    }

    private decimal FreeOf(AllowanceGroup group) =>
        (group.PerPerson * (group.MinAge is null ? party.Count : party.Grown)) - (count?.Uses.FirstOrDefault(u => u.Group.Key == group.Key)?.Amount ?? 0);
}

/// <summary>
/// Keeps several suggestions within the limits together: none may push an allowance or the value of the
/// trip over its limit, or take so much out of a shop that its receipt no longer brings the export slip.
/// </summary>
/// <param name="prices">The prices and limits it starts from.</param>
public sealed class BorderRoom(FinalPrices prices)
{
    private readonly Dictionary<string, decimal> _used = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, decimal> _left = [with(StringComparer.Ordinal)];
    private decimal _spent;

    /// <summary>The same room to try something in; the original stays as it is.</summary>
    public BorderRoom Copy()
    {
        var copy = new BorderRoom(prices) { _spent = _spent };
        foreach (var (key, kilos) in _used)
        {
            copy._used[key] = kilos;
        }

        foreach (var (id, sum) in _left)
        {
            copy._left[id] = sum;
        }

        return copy;
    }

    /// <summary>Notes that a line is bought at <paramref name="to"/>; false (and nothing noted) when a limit speaks against it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="to">The suggested market.</param>
    /// <param name="from">Where it would be bought now; null when it is planned at a market off the trip.</param>
    /// <param name="price">Last price paid at <paramref name="to"/>; without one its value is unknown and not counted.</param>
    public bool Take(ShoppingLine line, Market to, Market? from, PaidPrice? price)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(to);
        from ??= prices.PlannedAt(line);
        var group = prices.IsAbroad(to) && !(from is not null && prices.IsAbroad(from)) ? prices.GroupOf(line) : null;
        var used = group is null ? 0 : _used.GetValueOrDefault(group.Key);
        if (group is not null && !prices.Fits(group, line, used))
        {
            return false;
        }

        // What moves from one shop abroad to another is in the sum already.
        var spent = _spent;
        if (price is not null && prices.IsAbroad(to))
        {
            var more = FinalPrices.CostOf(line, price) - (from is not null && prices.IsAbroad(from) ? prices.PartOf(from, line) : 0);
            spent += Math.Max(0, more);
            if (more > 0 && !prices.StaysFree(to, spent))
            {
                return false;
            }
        }

        if (from is not null && prices.IsAbroad(from) && prices.SlipAt(from) is { } slip && prices.SumAt(from) > slip.Over)
        {
            var left = _left.GetValueOrDefault(from.Id) + prices.PartOf(from, line);
            if (prices.SumAt(from) - left <= slip.Over)
            {
                return false;
            }

            _left[from.Id] = left;
        }

        _spent = spent;
        if (group is not null)
        {
            _used[group.Key] = used + (FinalPrices.KilosOf(line) ?? 0);
        }

        return true;
    }
}
