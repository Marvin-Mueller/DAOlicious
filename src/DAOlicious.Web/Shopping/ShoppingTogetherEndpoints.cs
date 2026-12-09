using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Gemeinsam einkaufen" on the trip card (wishes 42b and 42c, docs/features/shopping-together.md): start a split of
/// the trip between the people shopping along (by department in one market, by market when
/// open lines wait in several of the trip's markets), move a department or market to the next
/// person, end it.
/// Plain form posts that patch the shopping list in place; the stored split bumps the list
/// version, so the other phones reload with it.
/// </summary>
public static class ShoppingTogetherEndpoints
{
    /// <summary>Starts (or restarts) the split with the people picked in the sheet.</summary>
    public const string StartPath = "/einkauf/zusammen";

    /// <summary>Moves one department to the next person.</summary>
    public const string MovePath = "/einkauf/zusammen/verschieben";

    /// <summary>Ends the split ("Beenden").</summary>
    public const string EndPath = "/einkauf/zusammen/beenden";

    /// <summary>Anchor of the trip card, so the page comes back to it.</summary>
    private const string Back = ShoppingEndpoints.PagePath + "#trip-market-heading";

    /// <summary>Maps the three posts.</summary>
    public static IEndpointRouteBuilder MapShoppingTogetherEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(StartPath, (IFormCollection form, HttpContext ctx, ShoppingListStore list, ProfileStore people,
            MarketWalkOrderStore walks, MarketStore markets, TimeProvider time) =>
        {
            var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var picked = Shoppers(form["person"].Select(p => p ?? ""), SignedIn.Account(ctx)?.ProfileId, known);
            var byMarket = OpenByMarket(list, walks, markets);
            if (ShoppingSplit.ByMarket(byMarket))
            {
                _ = list.StartTogether(ShoppingSplit.SuggestMarkets(picked, byMarket), time.GetUtcNow(), byMarket: true);
            }
            else if (list.TripMarketId() is { } market)
            {
                _ = list.StartTogether(ShoppingSplit.Suggest(picked, OpenByDepartment(list, walks.For(market))), time.GetUtcNow());
            }

            return Results.LocalRedirect(Back);
        });

        _ = app.MapPost(MovePath, (IFormCollection form, ShoppingListStore list, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var key = form["market"].ToString() is { Length: > 0 } market ? market : form["department"].ToString();
            list.MoveTogether(key, walks.For(list.TripMarketId()), time.GetUtcNow());
            return Results.LocalRedirect(Back);
        });

        _ = app.MapPost(EndPath, (IFormCollection _, ShoppingListStore list) =>
        {
            list.EndTogether();
            return Results.LocalRedirect(Back);
        });

        return app;
    }

    /// <summary>
    /// The people picked in the sheet that are people of the household, each once, this device's
    /// person first (docs/features/shopping-together.md), the others in the order picked.
    /// </summary>
    public static IReadOnlyList<string> Shoppers(IEnumerable<string> picked, string? me, IReadOnlySet<string> known)
    {
        ArgumentNullException.ThrowIfNull(picked);
        ArgumentNullException.ThrowIfNull(known);
        List<string> people = [.. picked.Where(known.Contains).Distinct(StringComparer.Ordinal)];
        if (me is not null && people.Remove(me))
        {
            people.Insert(0, me);
        }

        return people;
    }

    /// <summary>
    /// Open lines per market of the trip, in trip order, as the list's market sections count them
    /// (48b: lines bought anywhere join the current market; markets without open lines left out).
    /// </summary>
    public static IReadOnlyList<(string Market, int Open)> OpenByMarket(ShoppingListStore list, MarketWalkOrderStore walks, MarketStore markets)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(markets);
        var favourites = markets.FavouriteIds();
        var trip = list.TripMarketIds().Where(favourites.Contains).ToList();
        var open = ShoppingList.Merge(list.GetAll()).Where(l => !l.Done).ToList();
        return [.. ShoppingSections.Build(open, trip, walks.For, favourites)
            .Where(s => s.OnTrip && s.MarketId is not null && s.Open > 0)
            .Select(s => (s.MarketId!, s.Open))];
    }

    /// <summary>Open lines per department in the walk through the trip's market.</summary>
    public static IReadOnlyList<(string Department, int Open)> OpenByDepartment(ShoppingListStore list, IReadOnlyList<string>? walkOrder)
    {
        ArgumentNullException.ThrowIfNull(list);
        var open = ShoppingList.Merge(list.GetAll()).Where(l => !l.Done);
        return [.. ShoppingList.ByDepartment(open, walkOrder).Select(g => (g.Department, g.Lines.Count))];
    }
}
