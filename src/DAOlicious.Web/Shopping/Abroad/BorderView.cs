using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The trip across the border as the shopping list shows it, worked out once per request for the
/// parts of the page that need it. File reads only.
/// </summary>
public sealed class BorderView(
    ShoppingListStore list, MarketStore markets, ShoppingPriceStore prices, BorderTripStore trips, ExportSlipStore slips,
    ProfileStore profiles, GroupStore groups, FeatureAreaStore areas, AudienceResolver audiences, ExchangeRates rates, Texts texts, TimeProvider time,
    HistoryStore history, PriceBook book)
{
    /// <summary>Within these days the weekday alone names the day.</summary>
    private const int ClosingDays = 6;

    private readonly Lazy<BorderCount?> _count = new(() =>
    {
        var favourites = markets.Favourites();
        return MarketCountry.Home(texts.Language, favourites) is { } home
            ? BorderCount.Of(
                [.. list.GetAll(), .. TripPutAway.OfRunningTrip(list, history, time.GetUtcNow())], ShoppingMarketEndpoints.TripMarkets(list, favourites), favourites, home, PartyOf(trips, list, profiles, groups, time),
                areas.Shows(FeatureArea.Budget) ? prices.ByItem() : new Dictionary<string, IReadOnlyList<PaidPrice>>(), audiences.Today(), rates.Franc,
                list.TripStartedAt(), audiences.LocalDate, [.. slips.All().Where(s => s.Day == audiences.Today())])
            : null;
    });

    /// <summary>The count, or null when nothing is bought abroad.</summary>
    public BorderCount? Count => _count.Value;

    /// <summary>What an item costs in the end, on either side of the border.</summary>
    public FinalPrices Final => field ??= new FinalPrices(
        MarketCountry.Home(texts.Language, markets.Favourites()), markets.Favourites(), Count, Party, audiences.Today(), rates.Franc);

    /// <summary>Whether the trip pays off; null while too few prices are known on both sides.</summary>
    public TripGain? Gain => Count is { } count && areas.Shows(FeatureArea.Budget) && book.Purse.Own is { } own
        ? field ??= TripGain.Of(count, Final, book.ByItem(), markets.Favourites(), amount => book.Purse.Convert(amount, count.Rules.Currency, own), ByCar)
        : null;

    /// <summary>The fresh meat and fish that came the long way home: histamine grows with every hour it is warm.</summary>
    public IReadOnlyList<string> BroughtFresh(IEnumerable<ShoppingEntry> home) =>
        [.. home.Where(e => StockFoods.Default.IsFreshMeatOrFish(e.Name, e.Department) && markets.Favourites().Any(m => m.Id == e.BoughtAt && Final.IsAbroad(m)))
            .Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The household drives there.</summary>
    public bool ByCar => !trips.Get().NoCar;

    /// <summary>
    /// The next public holiday of the coming days on which a shop of this trip abroad stays closed although it is usually
    /// open then, while something is left to buy there. Today is no news: the market's own line says so.
    /// </summary>
    public (Market Shop, DateOnly Day)? Closing
    {
        get
        {
            if (Count is not { OpenAbroad.Count: > 0 })
            {
                return null;
            }

            var today = audiences.Today();
            return ShoppingMarketEndpoints.TripMarkets(list, markets.Favourites()).Where(Final.IsAbroad)
                .SelectMany(m => Enumerable.Range(1, ClosingDays).Select(d => (Shop: m, Day: today.AddDays(d))))
                .Where(x => PublicHolidays.Closes(x.Shop, x.Day))
                .OrderBy(x => x.Day)
                .Select(x => ((Market, DateOnly)?)x).FirstOrDefault();
        }
    }

    /// <summary>
    /// The slips that still matter: not redeemed yet, or only today (so a wrong tap can be taken back),
    /// and an unstamped one only while the goods may still leave.
    /// </summary>
    public IReadOnlyList<ExportSlip> Slips => field ??= [.. slips.All().Where(s => s.Earns && RuleOf(s) is { } rule
        && (s.RedeemedAt is { } done ? audiences.LocalDate(done) == audiences.Today() : s.Waits || audiences.Today() <= rule.LastDay(s.Day)))];

    /// <summary>What still has to happen at the border: paper without its stamp, and on the day of the purchase the customs app.</summary>
    public IReadOnlyList<ExportSlip> ToExport => [.. Slips.Where(s => s.RedeemedAt is null && (s.Digital ? IsNew(s) : s.StampedAt is null))];

    /// <summary>Bought today, so the goods are still on the way home.</summary>
    public bool IsNew(ExportSlip slip) => slip?.Day == audiences.Today();

    /// <summary>It can bring its money back at the next purchase: a digital one only once the goods have left.</summary>
    public bool IsReady(ExportSlip slip) => slip is { Waits: true } && !(slip.Digital && IsNew(slip));

    /// <summary>The digital slip, for a shop whose chain takes part and that never gave one here; else null.</summary>
    public DigitalSlipRule? DigitalFor(string marketId) =>
        markets.Favourites().FirstOrDefault(m => m.Id == marketId) is { } shop && MarketCountry.Of(shop) is { } country
            && ExportSlip.RuleOf(country, Home)?.Digital is { } digital && digital.Chains.Contains(shop.Chain)
            && !slips.All().Any(s => s.MarketId == marketId && s.Digital)
                ? digital
                : null;

    /// <summary>Slips to redeem at the shops of this trip; one from today belongs to the purchase just made and waits for the next trip.</summary>
    public IReadOnlyList<ExportSlip> SlipsOfTrip
    {
        get
        {
            var shops = ShoppingMarketEndpoints.TripMarkets(list, markets.Favourites());
            return [.. Slips.Where(s => s.Waits && s.Day < audiences.Today() && shops.Any(m => m.Id == s.MarketId))];
        }
    }

    /// <summary>The rule behind a slip.</summary>
    public ExportSlipRule? RuleOf(ExportSlip slip)
    {
        ArgumentNullException.ThrowIfNull(slip);
        return ExportSlip.RuleOf(slip.Country, Home);
    }

    /// <summary>What slips bring back, an estimate.</summary>
    public decimal Refund(IEnumerable<ExportSlip> of) => of.Sum(s => RuleOf(s)?.Refund(s.Amount) ?? 0);

    /// <summary>
    /// Taking the refund off the purchase could pull it under the limit, and the new receipt may earn
    /// no slip: then the money is better paid out in cash.
    /// </summary>
    /// <returns>The shop it is about, or null.</returns>
    public BorderShop? BetterInCash => Count?.Shops.FirstOrDefault(shop => shop is { Paid: false, Reached: true }
        && shop.Sum - Refund(SlipsOfTrip.Where(s => s.MarketId == shop.Id)) <= shop.Over);

    /// <summary>What to take along on this trip for slips on paper; empty once shopping has begun, then it is too late.</summary>
    public IReadOnlyList<string> ToTake => SlipsOfTrip.Any(s => !s.Digital) && !Shopping ? TakeAlong.For(list.GetAll()) : [];

    /// <summary>What of it is packed.</summary>
    public IReadOnlyList<string> Packed => TakeAlong.Packed(trips.Get(), TakeAlong.Since(audiences));

    private bool Shopping
    {
        get
        {
            var start = list.TripStartedAt();
            return list.GetAll().Concat(TripPutAway.OfRunningTrip(list, history, time.GetUtcNow()))
                .Any(e => e.Done && e.DoneAt is { } at && !(at < start) && audiences.LocalDate(at) == audiences.Today());
        }
    }

    private string? Home => MarketCountry.Home(texts.Language, markets.Favourites());

    /// <summary>The household asked not to see it on the list.</summary>
    public bool Hidden => trips.Get().Hidden;

    /// <summary>Everyone who can be picked, in display order.</summary>
    public IReadOnlyList<PersonProfile> People => profiles.GetAll();

    /// <summary>The people of the household.</summary>
    public IEnumerable<PersonProfile> Household => BorderParty.Household(People, groups.GetAll());

    /// <summary>Who comes along.</summary>
    public BorderParty Party => PartyOf(trips, list, profiles, groups, time);

    private static BorderParty PartyOf(BorderTripStore trips, ShoppingListStore list, ProfileStore profiles, GroupStore groups, TimeProvider time) =>
        BorderParty.Of(trips.Get(), list.Together(time.GetUtcNow()), profiles.GetAll(), groups.GetAll());
}
