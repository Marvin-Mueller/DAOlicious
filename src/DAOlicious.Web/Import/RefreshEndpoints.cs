using DAOlicious.Data;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Import;

/// <summary>
/// "Alle neu bewerten" as a plain form post. A minimal-API endpoint (not a Blazor
/// <c>@formname</c> handler) so the post works from any page, even when the page no
/// longer renders the form (e.g. the old-ratings notice disappeared in the meantime).
/// </summary>
public static class RefreshEndpoints
{
    /// <summary>Maps <c>POST /neu-bewerten</c>.</summary>
    public static IEndpointRouteBuilder MapRefreshEndpoints(this IEndpointRouteBuilder app)
    {
        // Binding the form (even unused) makes ASP.NET validate the antiforgery token (400 otherwise).
        _ = app.MapPost("/neu-bewerten", (IFormCollection form, IRecipeQuery recipes, IImportJobScheduler jobs) =>
        {
            _ = form;
            if (!HasRecipes(recipes))
            {
                return Results.LocalRedirect("/");
            }

            // Runs in the background; the status page shows "recipe x of n".
            var job = jobs.EnqueueRefreshAll();
            return Results.LocalRedirect($"/import/status/{job.Id}");
        });

        return app;
    }

    /// <summary>True when the database exists and holds at least one recipe.</summary>
    public static bool HasRecipes(IRecipeQuery recipes)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        try
        {
            return recipes.Query(new RecipeFilter(HideRed: false)).Count > 0;
        }
        catch (SqliteException)
        {
            return false; // no database yet
        }
    }
}
