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
    ShoppingListStore list, MarketStore markets, ShoppingPriceStore prices, BorderTripStore trips,
    ProfileStore profiles, GroupStore groups, FeatureAreaStore areas, AudienceResolver audiences, ExchangeRates rates, Texts texts, TimeProvider time,
    HistoryStore history)
{
    private readonly Lazy<BorderCount?> _count = new(() =>
    {
        var favourites = markets.Favourites();
        return MarketCountry.Home(texts.Language, favourites) is { } home
            ? BorderCount.Of(
                [.. list.GetAll(), .. TripPutAway.OfRunningTrip(list, history, time.GetUtcNow())], ShoppingMarketEndpoints.TripMarkets(list, favourites), favourites, home, PartyOf(trips, list, profiles, groups, time),
                areas.Shows(FeatureArea.Budget) ? prices.ByItem() : new Dictionary<string, IReadOnlyList<PaidPrice>>(), audiences.Today(), rates.Franc,
                list.TripStartedAt(), audiences.LocalDate)
            : null;
    });

    /// <summary>The count, or null when nothing is bought abroad.</summary>
    public BorderCount? Count => _count.Value;

    /// <summary>What an item costs in the end, on either side of the border.</summary>
    public FinalPrices Final => field ??= new FinalPrices(
        MarketCountry.Home(texts.Language, markets.Favourites()), markets.Favourites(), Count, Party, audiences.Today(), rates.Franc);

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
