using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The trip across the border as the shopping list shows it, worked out once per request for the
/// parts of the page that need it. File reads only.
/// </summary>
public sealed class BorderView(
    ShoppingListStore list, MarketStore markets, ShoppingPriceStore prices, BorderTripStore trips,
    ProfileStore profiles, FeatureAreaStore areas, AudienceResolver audiences, Texts texts, TimeProvider time)
{
    private readonly Lazy<BorderCount?> _count = new(() =>
    {
        var favourites = markets.Favourites();
        return MarketCountry.Home(texts.Language, favourites) is { } home
            ? BorderCount.Of(
                list.GetAll(), ShoppingMarketEndpoints.TripMarkets(list, favourites), favourites, home, PartyOf(trips, list, profiles, time),
                areas.Shows(FeatureArea.Budget) ? prices.ByItem() : new Dictionary<string, IReadOnlyList<PaidPrice>>(), audiences.Today())
            : null;
    });

    /// <summary>The count, or null when nothing is bought abroad.</summary>
    public BorderCount? Count => _count.Value;

    /// <summary>The household asked not to see it on the list.</summary>
    public bool Hidden => trips.Get().Hidden;

    /// <summary>Everyone who can be picked, in display order.</summary>
    public IReadOnlyList<PersonProfile> People => profiles.GetAll();

    /// <summary>Who comes along.</summary>
    public BorderParty Party => PartyOf(trips, list, profiles, time);

    private static BorderParty PartyOf(BorderTripStore trips, ShoppingListStore list, ProfileStore profiles, TimeProvider time) =>
        BorderParty.Of(trips.Get(), list.Together(time.GetUtcNow()), profiles.GetAll());
}
