using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// <c>POST /profile/areas</c>: saves which areas of the app the household uses (ADR 0078),
/// from the settings page, and <c>POST /profile/areas/all</c>: ends settling in (ADR 0099).
/// Antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class FeatureAreaEndpoints
{
    /// <summary>The settings page and the form's target.</summary>
    public const string Path = "/profile/areas";

    /// <summary>Target of "Show everything".</summary>
    public const string AllPath = "/profile/areas/all";

    /// <summary>Form field of one switched-on area (repeated).</summary>
    public const string Field = "area";

    /// <summary>Hidden form field of one area that waits (repeated): its switch is open, but not switched off.</summary>
    public const string WaitedField = "waited";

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
            if (form.ContainsKey(Marker))
            {
                areas.Save(FeatureAreaChoice.FromForm(form[Field]), FeatureAreaChoice.Named(form[WaitedField]));
            }

            return Results.LocalRedirect(Path);
        });
        _ = app.MapPost(AllPath, (IFormCollection form, FeatureAreaStore areas) =>
        {
            areas.ShowEverything();
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString()));
        });
        return app;
    }
}
