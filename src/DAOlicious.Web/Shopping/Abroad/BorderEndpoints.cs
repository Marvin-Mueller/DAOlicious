using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping.Abroad;

/// <summary>
/// The sheet behind the allowances on the shopping list (docs/plans/shopping-abroad.md): who
/// comes along, and hiding the whole thing. Plain form posts that patch the list in place.
/// </summary>
public static class BorderEndpoints
{
    /// <summary>Saves who comes along.</summary>
    public const string PartyPath = "/shopping/abroad/party";

    /// <summary>Hides the allowances (<c>hidden=1</c>) or shows them again.</summary>
    public const string HidePath = "/shopping/abroad/hide";

    /// <summary>Maps the posts.</summary>
    public static IEndpointRouteBuilder MapBorderEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PartyPath, (IFormCollection form, BorderTripStore trips, ProfileStore people, TimeProvider time) =>
        {
            var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var step = form["step"].ToString() switch { "plus" => 1, "minus" => -1, _ => 0 };
            _ = int.TryParse(form["others"], out var others);
            trips.Choose(form["person"].OfType<string>().Where(known.Contains), Math.Clamp(others, 0, BorderTripStore.MaxOthers) + step, time.GetUtcNow());
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        _ = app.MapPost(HidePath, (IFormCollection form, BorderTripStore trips) =>
        {
            trips.Hide(form["hidden"] == "1");
            return Results.LocalRedirect(ShoppingEndpoints.PagePath);
        });

        return app;
    }
}
