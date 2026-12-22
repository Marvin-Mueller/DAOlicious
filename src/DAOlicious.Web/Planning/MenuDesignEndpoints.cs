using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// "Eigenes Design" on <c>/week/menu</c> (docs/features/menu-booklet.md point 11): a short description
/// becomes a background job of the ingest, the page waits for it and shows the design. Plain form
/// posts, antiforgery checked by the form binding.
/// </summary>
public static class MenuDesignEndpoints
{
    /// <summary>Route that starts a design from a description.</summary>
    public const string CreatePath = MenuBookletPage.PagePath + "/design";

    /// <summary>Route that deletes an own design.</summary>
    public const string DeletePath = MenuBookletPage.PagePath + "/design/delete";

    /// <summary>Form field with the description.</summary>
    public const string TextField = "describe";

    /// <summary>Query parameter with the running job's id.</summary>
    public const string JobParam = "designing";

    /// <summary>Problem code: the household made the most designs for today.</summary>
    public const string ProblemLimit = "designs";

    /// <summary>Maps the routes.</summary>
    public static IEndpointRouteBuilder MapMenuDesignEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(CreatePath, (
            IFormCollection form, DraftReading reading, DraftStore drafts, IImportJobScheduler jobs, MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences) =>
        {
            var text = form[TextField].ToString();
            if (!reading.Enabled || string.IsNullOrWhiteSpace(text))
            {
                return Results.LocalRedirect(Back(form, form[MenuBookletPage.DesignParam], plan, occasions, audiences));
            }

            if (drafts.CreateDesign(text) is not { } id)
            {
                return Results.LocalRedirect($"{Back(form, form[MenuBookletPage.DesignParam], plan, occasions, audiences)}&{SavedMenuEndpoints.ProblemParam}={ProblemLimit}");
            }

            // The address names the design before it exists: once it does, the page simply shows it.
            var job = jobs.EnqueueDesignMenu(id);
            return Results.LocalRedirect(Back(form, MenuDesignStore.IdOf(id), plan, occasions, audiences, job.Id.ToString()));
        });

        _ = app.MapPost(DeletePath, (IFormCollection form, MenuDesignStore designs, MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences) =>
        {
            designs.Delete(form[MenuBookletPage.DesignParam]);
            return Results.LocalRedirect(Back(form, null, plan, occasions, audiences));
        });

        return app;
    }

    private static string Back(IFormCollection form, string? design, MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences, string? job = null)
    {
        var range = MenuRange.Of(form["occasion"], form["from"], form["to"], null, plan.GetAll(), occasions.GetAll(), audiences.Today());
        return MenuBookletPage.Href(range, form["title"], form[MenuBookletPage.ShowParam], design, form[MenuBookletPage.ToleranceParam], job ?? form[JobParam]);
    }
}
