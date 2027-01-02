using DAOlicious.Domain;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The sheet behind the allowances on the shopping list (docs/features/shopping-abroad.md): who
/// comes along, and hiding the whole thing. Plain form posts that patch the list in place.
/// </summary>
public static class BorderEndpoints
{
    /// <summary>Saves who comes along.</summary>
    public const string PartyPath = "/shopping/abroad/party";

    /// <summary>Hides the allowances (<c>hidden=1</c>) or shows them again.</summary>
    public const string HidePath = "/shopping/abroad/hide";

    /// <summary>By car (<c>car=1</c>) or not: only then the way costs something.</summary>
    public const string CarPath = "/shopping/abroad/car";

    /// <summary>Maps the posts.</summary>
    public static IEndpointRouteBuilder MapBorderEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PartyPath, (IFormCollection form, BorderView border, BorderTripStore trips, TimeProvider time) =>
        {
            var party = border.Party;
            var guests = form["guests"].ToString() switch { "plus" => 1, "minus" => -1, _ => 0 };
            trips.Choose(Toggle(party.PersonIds, form["person"], border.People), party.Others + guests, time.GetUtcNow());
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(HidePath, (IFormCollection form, BorderTripStore trips) =>
        {
            trips.Hide(form["hidden"] == "1");
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(CarPath, (IFormCollection form, BorderTripStore trips) =>
        {
            trips.Drive(form["car"] == "1");
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        return app;
    }

    /// <summary>The travellers after a tap on a person; the last one stays, someone has to drive.</summary>
    private static IReadOnlyList<string> Toggle(IReadOnlyList<string> chosen, string? tapped, IReadOnlyList<PersonProfile> people) => tapped switch
    {
        null => chosen,
        _ when !people.Any(p => p.Id == tapped) => chosen,
        _ when !chosen.Contains(tapped, StringComparer.Ordinal) => [.. chosen, tapped],
        _ when chosen.Count > 1 => [.. chosen.Where(id => id != tapped)],
        _ => chosen,
    };
}
