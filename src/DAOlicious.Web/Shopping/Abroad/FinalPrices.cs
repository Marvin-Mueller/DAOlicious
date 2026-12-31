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
public sealed class FinalPrices(string? home, IReadOnlyList<Market> favourites, BorderCount? count, BorderParty party, DateOnly today)
{
    /// <summary>After half a year a price is no basis for sending anyone to another shop.</summary>
    private const int MaxAgeDays = 183;

    /// <summary>Smaller differences are noise: another branch, a week later.</summary>
    private const decimal MinShare = 0.05m, MinSaving = 0.20m;

    private readonly HomeRules? _rules = home is null ? null : BorderRules.Default.Homes.GetValueOrDefault(home);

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

    /// <summary>
    /// <see cref="Compare(PaidPrice, PaidPrice)"/> for a line of the list: null as well when the cheaper
    /// price is across the border and the line's allowance has no room for it, because duty comes on top.
    /// </summary>
    public PriceGap? Compare(ShoppingLine line, PaidPrice there, PaidPrice here)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(there);
        var hasRoom = !IsAbroad(there) || GroupOf(line) is not { } group
            || (count?.OpenAbroad.Contains(line.Key) == true ? FreeOf(group) >= 0 : Fits(group, line, 0));
        return hasRoom ? Compare(there, here) : null;
    }

    /// <summary>Starts a round of suggestions, which together must respect the limits.</summary>
    public BorderRoom Room() => new(this);

    private bool IsOld(PaidPrice price) => DateOnly.FromDateTime(price.At.UtcDateTime).AddDays(MaxAgeDays) < today;

    /// <summary>Equal or unknown packs compare as they are, different sizes per kilogram, litre or piece.</summary>
    private static (decimal There, decimal Here, string? Unit)? Divisors(PackSize? there, PackSize? here) => (there, here) switch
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
    private bool IsAbroad(PaidPrice price) =>
        MarketOf(price) is { } market ? IsAbroad(market) : _rules is not null && price.Paid is { } paid && paid.Currency != _rules.Currency;

    internal bool IsAbroad(Market market) => _rules is not null && MarketCountry.Of(market) is { } country && country != home;

    internal ExportSlipRule? SlipAt(Market market) =>
        _rules is not null && MarketCountry.Of(market) is { } country && _rules.Slips.TryGetValue(country, out var slip) && slip.Holds(today) ? slip : null;

    internal decimal SumAt(Market market) => count?.Sums.GetValueOrDefault(market.Id) ?? 0;

    /// <summary>What the line adds to that market's sum now, all its packs together.</summary>
    internal decimal PartOf(Market market, ShoppingLine line) => count?.Parts.GetValueOrDefault((market.Id, line.Key)) ?? 0;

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
/// Keeps several suggestions within the limits together: none may push an allowance over its limit
/// or take so much out of a shop that its receipt no longer brings the export slip.
/// </summary>
/// <param name="prices">The prices and limits it starts from.</param>
public sealed class BorderRoom(FinalPrices prices)
{
    private readonly Dictionary<string, decimal> _used = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, decimal> _left = [with(StringComparer.Ordinal)];

    /// <summary>Notes that a line is bought at <paramref name="to"/>; false (and nothing noted) when a limit speaks against it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="to">The suggested market.</param>
    /// <param name="from">Where it would be bought now.</param>
    public bool Take(ShoppingLine line, Market to, Market? from)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(to);
        var group = prices.IsAbroad(to) && !(from is not null && prices.IsAbroad(from)) ? prices.GroupOf(line) : null;
        var used = group is null ? 0 : _used.GetValueOrDefault(group.Key);
        if (group is not null && !prices.Fits(group, line, used))
        {
            return false;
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

        if (group is not null)
        {
            _used[group.Key] = used + (FinalPrices.KilosOf(line) ?? 0);
        }

        return true;
    }
}
