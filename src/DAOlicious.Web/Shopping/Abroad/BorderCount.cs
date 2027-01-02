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
    /// else the last choice, else the household. Opening the shared list at home does not make
    /// anyone a traveller, and neither choice touches who eats ("Today for").
    /// </summary>
    public static BorderParty Of(BorderTrip trip, ShoppingTogether? together, IReadOnlyList<PersonProfile> people, IReadOnlyList<CookingGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(people);
        HashSet<string> ids = trip.ChosenAt is null ? [.. Household(people, groups).Select(p => p.Id)] : [.. trip.Persons];
        var others = trip.Others;
        if (together is not null && !(trip.ChosenAt > together.StartedAt))
        {
            ids = [.. together.Parts.Select(p => p.PersonId)];
            others = 0;
        }

        var known = people.Where(p => ids.Contains(p.Id)).ToList();
        return new BorderParty(
            [.. known.Select(p => p.Id)], others,
            known.Count + others == 0 ? 1 : known.Count(p => p.AgeGroup == AgeGroup.Adult));
    }

    /// <summary>Who lives here, as "Today for" sees it: the default group, without one everybody but visitors.</summary>
    public static IEnumerable<PersonProfile> Household(IReadOnlyList<PersonProfile> people, IReadOnlyList<CookingGroup> groups) =>
        CookingGroup.Household(groups, people) is { } home ? people.Where(p => home.MemberIds.Contains(p.Id)) : PersonProfile.Everyone(people);
}

/// <summary>What the list holds of one allowance.</summary>
/// <param name="Group">The allowance.</param>
/// <param name="Amount">Kilograms or litres on the list.</param>
/// <param name="Limit">What the people who come along may bring together.</param>
/// <param name="Lines">Items of the list that belong to it.</param>
/// <param name="Unweighed">Items of them without a weight or volume; they are not in <paramref name="Amount"/>.</param>
/// <param name="Unit">Unit to show: the one everything on the list is measured in, else the rule's "kg/l".</param>
public sealed record AllowanceUse(AllowanceGroup Group, decimal Amount, decimal Limit, int Lines, int Unweighed, string Unit)
{
    /// <summary>Amount above the limit, 0 when within it.</summary>
    public decimal Over => Math.Max(0, Amount - Limit);

    /// <summary>Worth a place on the list: three quarters of the limit are used.</summary>
    public bool Close => Amount > 0 && Amount * 4 >= Limit * 3;
}

/// <summary>What the price of a trip means at the border.</summary>
public enum ValueZone
{
    /// <summary>Below every limit.</summary>
    Plain = 0,

    /// <summary>The receipt is high enough for the export slip.</summary>
    Slip = 1,

    /// <summary>The goods are worth more than the travellers may bring without VAT: declare them.</summary>
    Declare = 2,
}

/// <summary>One shop abroad and how far its receipt is from the export slip: every receipt stands alone.</summary>
/// <param name="Id">Market id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Sum">What the next receipt there will come to; when <paramref name="Paid"/>, what the highest one of today came to.</param>
/// <param name="Over">The slip's limit; null without a rule for the country.</param>
/// <param name="Paid">The sum is from a receipt, nothing is left to buy there.</param>
public sealed record BorderShop(string Id, string Name, decimal Sum, decimal? Over, bool Paid)
{
    /// <summary>High enough for the slip.</summary>
    public bool Reached => Sum > Over;
}

/// <summary>What the list costs abroad, from the prices paid there, against the two limits on money.</summary>
/// <param name="Sum">Sum of the day's receipts and of the known prices of the rest, in euros with the shop's VAT.</param>
/// <param name="Unpriced">Names of the items without a price there; the real sum is higher.</param>
/// <param name="SlipOver">The export slip's limit; null without a rule or with more than one receipt.</param>
/// <param name="FreeUpTo">The value limit of everyone who comes along, as a price in the shop (converted, VAT added).</param>
/// <param name="FreeAtHome">The same limit in the home currency.</param>
/// <param name="People">How many people the limit is for.</param>
public sealed record BorderValue(decimal Sum, IReadOnlyList<string> Unpriced, decimal? SlipOver, decimal FreeUpTo, decimal FreeAtHome, int People)
{
    /// <summary>Where the sum lies; the higher limit wins.</summary>
    public ValueZone Zone => this switch
    {
        _ when Sum > FreeUpTo => ValueZone.Declare,
        _ when Sum > SlipOver => ValueZone.Slip,
        _ => ValueZone.Plain,
    };

    /// <summary>Right end of the scale: a little more than the highest of sum and limit.</summary>
    private decimal End => Math.Max(Sum, FreeUpTo) * 1.1m;

    /// <summary>Place of an amount on the scale in percent.</summary>
    public int At(decimal amount) => (int)Math.Clamp(amount * 100 / End, 0, 100);
}

/// <summary>
/// A shopping trip across the border counted against the customs rules. Pure: entries, markets and
/// prices in, numbers out.
/// </summary>
/// <param name="Rules">Rules of the household's country.</param>
/// <param name="Uses">Every allowance in the order of the rules.</param>
/// <param name="Slip">The export slip rule of the shop's country; null when there is none (any more).</param>
/// <param name="Sums">What the next receipt comes to so far per market abroad (by id), in the money paid there.</param>
/// <param name="Parts">What each open line (by merge key) adds to the sum of its market (by id).</param>
/// <param name="Value">What it costs; null when no price paid there is known.</param>
/// <param name="OpenAbroad">Merge keys of the open lines bought abroad; the others are paid at home.</param>
/// <param name="Shops">The shops abroad of this day, one receipt each.</param>
public sealed record BorderCount(HomeRules Rules, IReadOnlyList<AllowanceUse> Uses, ExportSlipRule? Slip, IReadOnlyDictionary<string, decimal> Sums,
    IReadOnlyDictionary<(string Market, string Line), decimal> Parts, BorderValue? Value, IReadOnlySet<string> OpenAbroad, IReadOnlyList<BorderShop> Shops)
{
    /// <summary>Everything bought abroad on this trip, ticked or not, with its shop.</summary>
    public IReadOnlyList<(ShoppingEntry Entry, Market Shop)> Bought { get; init; } = [];

    /// <summary>
    /// Counts the list, or null when nothing is bought abroad: the trip's current market is at home
    /// (or unknown) and no line waits for a market abroad.
    /// </summary>
    /// <param name="entries">Everything on the list, ticked or not, and what the running trip already took off it: what lies in the cart crosses the border too.</param>
    /// <param name="trip">The trip's markets, the current one first.</param>
    /// <param name="favourites">The household's markets, for lines with a market of their own.</param>
    /// <param name="home">The household's country.</param>
    /// <param name="party">Who comes along.</param>
    /// <param name="prices">Every known price per item (<see cref="ShoppingPriceStore.ByItem"/>).</param>
    /// <param name="today">Today, for rules that end.</param>
    /// <param name="since">When the trip began.</param>
    /// <param name="dayOf">The household's day of a moment (UTC when not given); what was ticked off on another day is at home.</param>
    /// <param name="receipts">Today's receipts from abroad: they replace the estimate for what was ticked off at their shop before.</param>
    /// <param name="rate">The newest exchange rate; null = the one of the rules.</param>
    public static BorderCount? Of(
        IReadOnlyList<ShoppingEntry> entries, IReadOnlyList<Market> trip, IReadOnlyList<Market> favourites, string? home,
        BorderParty party, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, DateOnly today, EuroRate? rate = null,
        DateTimeOffset? since = null, Func<DateTimeOffset, DateOnly>? dayOf = null, IReadOnlyList<ExportSlip>? receipts = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(favourites);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(prices);
        if (home is null || !BorderRules.Default.Homes.TryGetValue(home, out var stored))
        {
            return null;
        }

        var rules = stored with { Rate = rate ?? stored.Rate };

        var known = favourites.Concat(trip).DistinctBy(m => m.Id).ToDictionary(m => m.Id, StringComparer.Ordinal);
        var current = trip.Count > 0 ? trip[0] : null;
        // A ticked line crosses the border from where it was ticked, wherever the trip went on to. The allowances
        // are per day, so an earlier trip of the same day still counts, one of another day does not.
        var day = dayOf ?? (at => DateOnly.FromDateTime(at.UtcDateTime));
        var bought = ShoppingList.Bought(entries)
            .Where(e => !e.Done || (trip.Count > 0 && e.DoneAt is { } at && day(at) == today))
            .Select(e => (Entry: e, Market: known.GetValueOrDefault((e.Done ? e.BoughtAt : e.MarketId) ?? "") ?? (e.Done ? null : current)))
            .Where(e => Abroad(e.Market, home))
            .ToList();
        // At a shop at home the goods of a trip that is over are no news.
        if (!Abroad(current, home) && bought.TrueForAll(b => b.Entry.Done && b.Entry.DoneAt < since))
        {
            return null;
        }

        var paid = (receipts ?? []).ToLookup(r => r.MarketId, StringComparer.Ordinal);
        var shops = bought.Select(b => b.Market!).Concat(paid.Select(p => known.GetValueOrDefault(p.Key)).OfType<Market>())
            .DefaultIfEmpty(current!).DistinctBy(m => m.Id)
            .OrderBy(m => trip.TakeWhile(t => t.Id != m.Id).Count()).ToList();
        var slip = SlipOf(MarketCountry.Of(shops[0]));
        // What was ticked before a receipt was saved is on it; what came later goes onto the next one.
        var unpaid = bought.Where(b => !(b.Entry.Done && paid[b.Market!.Id].Any(r => !(b.Entry.DoneAt > r.SavedAt)))).ToLookup(b => b.Market!.Id, b => b.Entry, StringComparer.Ordinal);
        var costs = shops.ConvertAll(shop => CostAt(shop, unpaid[shop.Id], prices, SharesItsName(shop, known.Values)));
        var free = rules.ValueLimit * party.Count;
        List<BorderShop> perShop =
        [
            // Until something open there has a price, the paid amount is all there is to say.
            .. shops.Zip(costs).Select(x => paid.Contains(x.First.Id) && x.Second.Sum == 0
                ? new BorderShop(x.First.Id, x.First.Name, paid[x.First.Id].Max(r => r.Amount), SlipOf(MarketCountry.Of(x.First))?.Over, true)
                : new BorderShop(x.First.Id, x.First.Name, x.Second.Sum, SlipOf(MarketCountry.Of(x.First))?.Over, false)),
            // A shop that is no favourite any more: its goods are in the car all the same.
            .. paid.Where(p => shops.TrueForAll(s => s.Id != p.Key))
                .Select(p => new BorderShop(p.Key, p.First().Market, p.Max(r => r.Amount), SlipOf(p.First().Country)?.Over, true)),
        ];
        // One bar can only show the distance to the slip when everything is on one receipt.
        var oneReceipt = perShop.Count == 1 && paid[perShop[0].Id].Count() + (unpaid.Contains(perShop[0].Id) ? 1 : 0) == 1;
        var value = new BorderValue(
            costs.Sum(c => c.Sum) + paid.Sum(p => p.Sum(r => r.Amount)), [.. costs.SelectMany(c => c.Unpriced)], oneReceipt ? slip?.Over : null,
            FreeUpTo(rules, party, slip), free, party.Count);
        return new BorderCount(
            rules, Count(rules, [.. bought.Select(b => b.Entry)], party), slip,
            shops.Zip(costs).ToDictionary(x => x.First.Id, x => x.Second.Sum, StringComparer.Ordinal),
            shops.Zip(costs).SelectMany(x => x.Second.Parts.Select(p => (Shop: x.First.Id, Line: p.Key, p.Value))).ToDictionary(p => (p.Shop, p.Line), p => p.Value), value.Sum > 0 ? value : null,
            bought.Where(b => !b.Entry.Done).Select(b => ShoppingList.KeyOf(b.Entry.Name)).ToHashSet(StringComparer.Ordinal), perShop)
        {
            Bought = bought.ConvertAll(b => (b.Entry, b.Market!)),
        };

        ExportSlipRule? SlipOf(string? country)
        {
            return country is not null && rules.Slips.TryGetValue(country, out var rule) && rule.Holds(today) ? rule : null;
        }
    }

    /// <summary>The value limit of everyone who comes along as a price in the shop: converted, with the VAT the receipt shows.</summary>
    internal static decimal FreeUpTo(HomeRules rules, BorderParty party, ExportSlipRule? slip) =>
        rules.ValueLimit * party.Count / rules.Rate.Euro * (1 + ((slip?.Vat ?? 0) / 100));

    private static bool Abroad(Market? market, string home) =>
        market is not null && MarketCountry.Of(market) is { } country && country != home;

    /// <summary>Prices are noted by the market's name: with a "Lidl" on each side one without a currency may be from either.</summary>
    private static bool SharesItsName(Market shop, IEnumerable<Market> known) =>
        known.Any(m => ShoppingPriceStore.SameMarket(m.Name, shop.Name) && MarketCountry.Of(m) != MarketCountry.Of(shop));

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
                sizes.Sum(s => s.Size?.Amount ?? 0) / 1000,
                group.PerPerson * (group.MinAge is null ? party.Count : party.Grown),
                sizes.DistinctBy(s => s.Key).Count(),
                sizes.Where(s => s.Size is null).DistinctBy(s => s.Key).Count(),
                UnitOf(group, [.. sizes.Select(s => s.Size?.Unit).OfType<string>().Distinct(StringComparer.Ordinal)]));
        })];
    }

    /// <summary>"kg/l" of the rule as the one unit on the list, when there is only one.</summary>
    private static string UnitOf(AllowanceGroup group, IReadOnlyList<string> units) => (group.Unit, units) switch
    {
        ("kg/l", [PackSize.Grams]) => "kg",
        ("kg/l", [PackSize.Millilitres]) => "l",
        _ => group.Unit,
    };

    /// <summary>Weight or volume of an entry; an own line carries its amount in the name ("1 kg Hackfleisch").</summary>
    private static PackSize? SizeOf(ShoppingEntry entry) =>
        (PackSize.OfLine(entry.Amount, entry.Unit) ?? LineSize.Of(entry.Name)) is { Unit: not PackSize.Pieces } size ? size : null;

    /// <summary>As the sum counts it: also what is usually at home, and with the amount an own line has in its name.</summary>
    internal static ShoppingEntry Sized(ShoppingEntry entry) =>
        entry.Amount is null && LineSize.Of(entry.Name) is { } named
            ? entry with { Basic = false, Amount = (double)named.Amount, Unit = named.Unit }
            : entry with { Basic = false };

    /// <summary>Only prices paid at this market, in its currency.</summary>
    private static (decimal Sum, IReadOnlyDictionary<string, decimal> Parts, IReadOnlyList<string> Unpriced) CostAt(Market shop, IEnumerable<ShoppingEntry> entries, IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>> prices, bool ambiguous)
    {
        var money = MarketCountry.Currency(shop);
        var paidHere = new Dictionary<string, PaidPrice>(StringComparer.Ordinal);
        foreach (var (item, paid) in prices)
        {
            if (paid.FirstOrDefault(p => ShoppingPriceStore.SameMarket(p.Market, shop.Name) && (p.Currency is null ? !ambiguous : p.Currency == money)) is { } price)
            {
                paidHere[item] = price;
            }
        }

        var bought = entries.Select(Sized).ToList();
        return (
            ShoppingCost.Of(bought, paidHere).Sum,
            bought.Where(e => !e.Done).GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => ShoppingCost.Of(g, paidHere).Sum, StringComparer.Ordinal),
            [.. bought.Select(e => e.Name).Where(n => ShoppingPriceStore.For(paidHere, n) is null).DistinctBy(ShoppingPriceStore.Key)]);
    }
}
