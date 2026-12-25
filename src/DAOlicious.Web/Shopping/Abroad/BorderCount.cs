using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>Who counts for the allowances.</summary>
/// <param name="PersonIds">The household's people who come along.</param>
/// <param name="Others">Further people.</param>
/// <param name="Grown">How many of them may bring alcohol (children and further people do not count).</param>
public sealed record BorderParty(IReadOnlyList<string> PersonIds, int Others, int Grown)
{
    /// <summary>Everyone in the car, at least one.</summary>
    public int Count => Math.Max(1, PersonIds.Count + Others);

    /// <summary>
    /// The people in the shop: those of a running "shopping together" unless someone chose later,
    /// else the last choice, else the person at this device (or the household's first adult), so a
    /// limit is never shown too high. Opening the shared list at home does not make anyone a traveller.
    /// </summary>
    public static BorderParty Of(BorderTrip trip, ShoppingTogether? together, IReadOnlyList<PersonProfile> people, string? me = null)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(people);
        HashSet<string> ids = [.. trip.Persons];
        var others = trip.Others;
        if (together is not null && !(trip.ChosenAt > together.StartedAt))
        {
            ids = [.. together.Parts.Select(p => p.PersonId)];
            others = 0;
        }
        else if (trip.ChosenAt is null && (people.FirstOrDefault(p => p.Id == me) ?? people.FirstOrDefault(p => p.AgeGroup == AgeGroup.Adult)) is { } alone)
        {
            ids = [alone.Id];
        }

        var known = people.Where(p => ids.Contains(p.Id)).ToList();
        return new BorderParty(
            [.. known.Select(p => p.Id)], others,
            known.Count + others == 0 ? 1 : known.Count(p => p.AgeGroup == AgeGroup.Adult));
    }
}

/// <summary>What the list holds of one allowance.</summary>
/// <param name="Group">The allowance.</param>
/// <param name="Amount">Kilograms or litres on the list.</param>
/// <param name="Limit">What the people who come along may bring together.</param>
/// <param name="Lines">Items of the list that belong to it.</param>
/// <param name="Unweighed">Items of them without a weight or volume; they are not in <paramref name="Amount"/>.</param>
public sealed record AllowanceUse(AllowanceGroup Group, decimal Amount, decimal Limit, int Lines, int Unweighed)
{
    /// <summary>Amount above the limit, 0 when within it.</summary>
    public decimal Over => Math.Max(0, Amount - Limit);

    /// <summary>Worth a place on the list: three quarters of the limit are used.</summary>
    public bool Close => Amount > 0 && Amount * 4 >= Limit * 3;
}

/// <summary>How far the receipt of one market is from the export slip.</summary>
/// <param name="Rule">The rule of the market's country.</param>
/// <param name="Sum">Estimated receipt from the prices paid there; null when too few are known.</param>
public sealed record SlipDistance(ExportSlipRule Rule, decimal? Sum)
{
    /// <summary>The estimate is above the limit.</summary>
    public bool Reached => Sum > Rule.Over;

    /// <summary>Worth a place on the list: at least half of the limit is in the basket.</summary>
    public bool Close => Sum * 2 >= Rule.Over;

    /// <summary>What is missing; null when the receipt cannot be estimated or is high enough.</summary>
    public decimal? Missing => Sum is { } sum && !Reached ? Rule.Over - sum : null;
}

/// <summary>
/// A shopping trip across the border counted against the customs rules. Pure: entries, markets and
/// prices in, numbers out.
/// </summary>
/// <param name="Rules">Rules of the household's country.</param>
/// <param name="Uses">Every allowance in the order of the rules.</param>
/// <param name="Slip">Distance to the export slip; null when the country has no rule (any more).</param>
public sealed record BorderCount(HomeRules Rules, IReadOnlyList<AllowanceUse> Uses, SlipDistance? Slip)
{
    /// <summary>
    /// Counts the list, or null when nothing is bought abroad: the trip's current market is at home
    /// (or unknown) and no line waits for a market abroad.
    /// </summary>
    /// <param name="entries">Everything on the list, ticked or not: what lies in the cart crosses the border too.</param>
    /// <param name="trip">The trip's markets, the current one first.</param>
    /// <param name="favourites">The household's markets, for lines with a market of their own.</param>
    /// <param name="home">The household's country.</param>
    /// <param name="party">Who comes along.</param>
    /// <param name="prices">Every known price per item (<see cref="ShoppingPriceStore.ByItem"/>).</param>
    /// <param name="today">Today, for rules that end.</param>
    public static BorderCount? Of(
        IReadOnlyList<ShoppingEntry> entries, IReadOnlyList<Market> trip, IReadOnlyList<Market> favourites, string? home,
        BorderParty party, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(favourites);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(prices);
        if (home is null || !BorderRules.Default.Homes.TryGetValue(home, out var rules))
        {
            return null;
        }

        var known = favourites.Concat(trip).DistinctBy(m => m.Id).ToDictionary(m => m.Id, StringComparer.Ordinal);
        var current = trip.Count > 0 ? trip[0] : null;
        var bought = ShoppingList.Bought(entries)
            .Select(e => (Entry: e, Market: e.MarketId is { } id && known.TryGetValue(id, out var market) ? market : current))
            .Where(e => Abroad(e.Market, home))
            .ToList();
        if (bought.Count == 0 && !Abroad(current, home))
        {
            return null;
        }

        // One receipt means one market: the current one, or the only one abroad with lines.
        var shop = current;
        if (!Abroad(current, home))
        {
            shop = bought.Select(b => b.Market!).DistinctBy(m => m.Id).ToList() is [var only] ? only : null;
        }

        return new BorderCount(rules, Count(rules, [.. bought.Select(b => b.Entry)], party), shop is null
            ? null
            : SlipAt(rules, shop, [.. bought.Where(b => b.Market!.Id == shop.Id).Select(b => b.Entry)], prices, today));
    }

    private static bool Abroad(Market? market, string home) =>
        market is not null && MarketCountry.Of(market) is { } country && country != home;

    private static List<AllowanceUse> Count(HomeRules rules, List<ShoppingEntry> entries, BorderParty party)
    {
        var byGroup = entries
            .Select(e => (Entry: e, Group: rules.Groups.FirstOrDefault(g => g.Holds(e.Name, e.Department))))
            .Where(e => e.Group is not null)
            .ToLookup(e => e.Group!.Key, e => e.Entry, StringComparer.Ordinal);
        return [.. rules.Groups.Select(group =>
        {
            var sizes = byGroup[group.Key].Select(e => (Key: ShoppingList.KeyOf(e.Name), Size: SizeOf(e))).ToList();
            return new AllowanceUse(
                group,
                sizes.Sum(s => s.Size ?? 0) / 1000,
                group.PerPerson * (group.MinAge is null ? party.Count : party.Grown),
                sizes.DistinctBy(s => s.Key).Count(),
                sizes.Where(s => s.Size is null).DistinctBy(s => s.Key).Count());
        })];
    }

    /// <summary>Grams or millilitres of an entry; an own line carries its amount in the name ("1 kg Hackfleisch").</summary>
    private static decimal? SizeOf(ShoppingEntry entry) =>
        (PackSize.OfLine(entry.Amount, entry.Unit) ?? PackSize.InName(entry.Name)) is { Unit: not PackSize.Pieces } size ? size.Amount : null;

    private static SlipDistance? SlipAt(
        HomeRules rules, Market shop, List<ShoppingEntry> entries, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, DateOnly today)
    {
        if (MarketCountry.Of(shop) is not { } country || !rules.Slips.TryGetValue(country, out var rule) || !rule.Holds(today))
        {
            return null;
        }

        // Only prices paid at this market: another one's may be in another currency.
        var paidHere = new Dictionary<string, PaidPrice>(StringComparer.Ordinal);
        foreach (var (item, paid) in prices)
        {
            if (paid.FirstOrDefault(p => ShoppingPriceStore.SameMarket(p.Market, shop.Name)) is { } price)
            {
                paidHere[item] = price;
            }
        }

        var cost = ShoppingCost.Of(entries.Select(e => e with { Basic = false }), paidHere);
        return new SlipDistance(rule, cost.Estimable ? cost.Sum : null);
    }
}
