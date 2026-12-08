using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Gemeinsam einkaufen" on the trip card (wish 42b, docs/plans/shopping-together.md): start a split of the trip in
/// one market between the people shopping along, move a department to the next person, end it.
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
            MarketWalkOrderStore walks, TimeProvider time) =>
        {
            var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var picked = Shoppers(form["person"].Select(p => p ?? ""), SignedIn.Account(ctx)?.ProfileId, known);
            if (list.TripMarketId() is { } market)
            {
                _ = list.StartTogether(ShoppingSplit.Suggest(picked, OpenByDepartment(list, walks.For(market))), time.GetUtcNow());
            }

            return Results.LocalRedirect(Back);
        });

        _ = app.MapPost(MovePath, (IFormCollection form, ShoppingListStore list, MarketWalkOrderStore walks, TimeProvider time) =>
        {
            list.MoveTogether(form["department"].ToString(), walks.For(list.TripMarketId()), time.GetUtcNow());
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
    /// person first (docs/plans/shopping-together.md point 5), the others in the order picked.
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

    /// <summary>Open lines per department in the walk through the trip's market.</summary>
    public static IReadOnlyList<(string Department, int Open)> OpenByDepartment(ShoppingListStore list, IReadOnlyList<string>? walkOrder)
    {
        ArgumentNullException.ThrowIfNull(list);
        var open = ShoppingList.Merge(list.GetAll()).Where(l => !l.Done);
        return [.. ShoppingList.ByDepartment(open, walkOrder).Select(g => (g.Department, g.Lines.Count))];
    }
}
