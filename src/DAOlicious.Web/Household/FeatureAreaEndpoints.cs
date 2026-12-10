namespace DAOlicious.Web.Household;

/// <summary>
/// <c>POST /profile/bereiche</c>: saves which areas of the app the household uses (ADR 0078),
/// from the settings page or the first-setup card. Antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class FeatureAreaEndpoints
{
    /// <summary>The settings page and the form's target.</summary>
    public const string Path = "/profile/bereiche";

    /// <summary>Form field of one switched-on area (repeated).</summary>
    public const string Field = "area";

    /// <summary>
    /// Hidden form field that says the area switches were part of the form, so a form with
    /// every switch off is read as "all off", and a form without them changes nothing.
    /// </summary>
    public const string Marker = "areas";

    /// <summary>Maps the endpoint.</summary>
    public static IEndpointRouteBuilder MapFeatureAreaEndpoints(this IEndpointRouteBuilder app)
    {
        // Back to the page itself: a switch saves on its own, the moved switch is the feedback.
        _ = app.MapPost(Path, (IFormCollection form, FeatureAreaStore areas) =>
        {
            _ = SaveFrom(form, areas);
            return Results.LocalRedirect(Path);
        });
        return app;
    }

    /// <summary>Saves the switches of a form when it carried them; true when it did.</summary>
    public static bool SaveFrom(IFormCollection form, FeatureAreaStore areas)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(areas);
        if (!form.ContainsKey(Marker))
        {
            return false;
        }

        areas.Save(FeatureAreaChoice.FromForm(form[Field]));
        return true;
    }
}
