using DAOlicious.Web.Household;

namespace DAOlicious.Web.Guests;

/// <summary>
/// The guest page and its forms work on the household whose link was opened (ADR 0036, decision 6).
/// Nobody is signed in there, or somebody of another household is, so only the link can say it.
/// </summary>
public static class GuestHousehold
{
    /// <summary>
    /// Settles the household before the page or a form resolves its stores, and only while the
    /// guest route runs. Register after <c>UseStatusCodePages…</c>: an error page rendered for a
    /// failed guest request is then back in the visitor's own household.
    /// </summary>
    public static IApplicationBuilder UseGuestHousehold(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use((context, next) =>
            Owner(context) is { } household ? HouseholdRegistry.RunAsAsync(context, household, next) : next(context));
    }

    private static HouseholdStores? Owner(HttpContext context) =>
        context.Request.Path.StartsWithSegments(GuestEndpoints.GuestPath, StringComparison.OrdinalIgnoreCase)
        && context.GetRouteValue("token") is string token
            ? context.RequestServices.GetRequiredService<HouseholdRegistry>().OwnerOfGuestLink(token)
            : null;
}
