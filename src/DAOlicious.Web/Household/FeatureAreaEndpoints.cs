using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// <c>POST /profile/areas</c>: saves which areas of the app the household uses (ADR 0078),
/// from the settings page, <c>POST /profile/areas/all</c>: ends settling in (ADR 0099), and
/// <c>POST /profile/areas/unused</c>: the answer to "hide this area?" on the start page.
/// Antiforgery-validated by <c>UseAntiforgery()</c>.
/// </summary>
public static class FeatureAreaEndpoints
{
    /// <summary>The settings page and the form's target.</summary>
    public const string Path = "/profile/areas";

    /// <summary>Target of "Show everything".</summary>
    public const string AllPath = "/profile/areas/all";

    /// <summary>Target of the start page's line about an area nobody uses.</summary>
    public const string UnusedPath = "/profile/areas/unused";

    /// <summary>Form field of the answer: <see cref="Hide"/>, <see cref="Keep"/> or <see cref="Undo"/>.</summary>
    public const string AnswerField = "answer";

    /// <summary>Hide the area.</summary>
    public const string Hide = "hide";

    /// <summary>Leave it and never ask again.</summary>
    public const string Keep = "keep";

    /// <summary>Show it again right after hiding it.</summary>
    public const string Undo = "undo";

    /// <summary>Query parameter of the start page that names the area just hidden.</summary>
    public const string HiddenParam = "hidden";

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
        _ = app.MapPost(UnusedPath, (IFormCollection form, FeatureAreaStore areas, UnusedAreas unused) =>
        {
            // Only the areas the line asks about, so nothing else can be switched here.
            if (FeatureAreaChoice.Named(form[Field]) is not [var area] || !AreaUses.MayHide.Contains(area))
            {
                return Results.LocalRedirect("/");
            }

            var answer = form[AnswerField].ToString();
            if (answer == Undo)
            {
                if (areas.Get().SwitchedOff(area))
                {
                    areas.Switch(area, on: true);
                }
            }
            // A page stored on another phone may still ask about an area that was kept or used since.
            else if (answer is Hide or Keep && unused.Suggested() == area)
            {
                areas.Answer(area, hide: answer == Hide);
                return Results.LocalRedirect(answer == Hide ? $"/?{HiddenParam}={area}" : "/");
            }

            return Results.LocalRedirect("/");
        });
        return app;
    }
}
