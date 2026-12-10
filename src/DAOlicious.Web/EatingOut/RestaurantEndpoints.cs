using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Form posts of the "Restaurants" half of <c>/auswaerts</c> (wish 46b, docs/features/restaurant-memory.md):
/// add, edit, remove and restore a restaurant, keep a visit, answer "Tolerated it?" per order.
/// Antiforgery is checked by the form binding; orders only for people of this household.
/// </summary>
public static class RestaurantEndpoints
{
    /// <summary>The list of the household's restaurants.</summary>
    public const string PagePath = "/auswaerts/restaurants";

    /// <summary>Prefix of a dish field in the visit form: <c>dish-&lt;person id&gt;</c>.</summary>
    public const string DishField = "dish-";

    /// <summary>Value of the answer form's <c>from</c> field when it was sent from the Today card.</summary>
    public const string FromToday = "today";

    /// <summary>Where an answer from the Today card returns to.</summary>
    private const string TodayCardPath = "/#today-card";

    /// <summary>Detail page of one restaurant.</summary>
    public static string PathOf(string id) => $"{PagePath}/{Uri.EscapeDataString(id)}";

    /// <summary>Where the "Tolerated it?" answers of one restaurant are posted.</summary>
    public static string AnswerPath(string id) => $"{PathOf(id)}/vertragen";

    /// <summary>Maps the restaurant routes.</summary>
    public static IEndpointRouteBuilder MapRestaurantEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PagePath + "/neu", (IFormCollection form, RestaurantStore restaurants) =>
            restaurants.Add(form["name"], form["place"]) is { } added
                ? Results.LocalRedirect(PathOf(added.Id))
                : Results.LocalRedirect($"{PagePath}?problem=name"));

        _ = app.MapPost(PagePath + "/{id}/aendern", (string id, IFormCollection form, RestaurantStore restaurants) =>
            Results.LocalRedirect(restaurants.Edit(id, form["name"], form["place"]) ? PathOf(id) : PagePath));

        _ = app.MapPost(PagePath + "/loeschen", (IFormCollection form, RestaurantStore restaurants) =>
        {
            var id = form["id"].ToString();
            return Results.LocalRedirect(restaurants.Remove(id) ? $"{PagePath}?geloescht={Uri.EscapeDataString(id)}" : PagePath);
        });

        _ = app.MapPost(PagePath + "/zurueck", (IFormCollection form, RestaurantStore restaurants) =>
        {
            var id = form["id"].ToString();
            return Results.LocalRedirect(restaurants.Restore(id) ? PathOf(id) : PagePath);
        });

        _ = app.MapPost(PagePath + "/{id}/besuch", (string id, IFormCollection form, RestaurantStore restaurants, ProfileStore people, AudienceResolver audiences) =>
        {
            if (restaurants.Find(id) is null)
            {
                return Results.LocalRedirect(PagePath);
            }

            var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var orders = form.Keys
                .Where(k => k.StartsWith(DishField, StringComparison.Ordinal) && known.Contains(k[DishField.Length..]))
                .Select(k => (k[DishField.Length..], (string?)form[k].ToString()));
            var on = DayOf(form["on"], audiences.Today());
            return Results.LocalRedirect(restaurants.AddVisit(id, on, orders) is null
                ? $"{PathOf(id)}?problem=leer"
                : PathOf(id));
        });

        _ = app.MapPost(PagePath + "/{id}/vertragen", (string id, IFormCollection form, RestaurantStore restaurants) =>
        {
            bool? answer = form["tolerated"].ToString() switch
            {
                "true" => true,
                "false" => false,
                _ => null,
            };
            var person = form["personId"].ToString();
            _ = restaurants.Answer(id, form["visitId"], person, answer);
            // From the Today card the next morning (TodayRestaurantAsk) back to the card, else to the person on the detail page.
            return Results.LocalRedirect(form["from"] == FromToday ? TodayCardPath : $"{PathOf(id)}#p-{Uri.EscapeDataString(person)}");
        });

        return app;
    }

    /// <summary>The visit's day from the date field; today when empty, invalid or in the future.</summary>
    internal static DateOnly DayOf(string? value, DateOnly today) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) && day <= today
            ? day
            : today;
}
