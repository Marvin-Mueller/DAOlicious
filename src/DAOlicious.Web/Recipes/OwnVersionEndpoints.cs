using DAOlicious.Data;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Unsere Fassung löschen" (docs/features/our-version.md): removes the household's own
/// version, so the original shows again. The request itself rates nothing (ADR 0013); where the
/// household makes ingredients itself (ADR 0073), a job does.
/// </summary>
public static class OwnVersionEndpoints
{
    /// <summary>Path of the delete post.</summary>
    public const string DeletePath = RecipeChrome.DeleteOwnPath;

    /// <summary>Maps the route; called from <see cref="RecipeEndpoints.MapRecipeEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapOwnVersionEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(DeletePath, (IFormCollection form, IRecipeQuery recipes, IRecipeCommands commands, IImportJobScheduler jobs) =>
        {
            var id = form["recipeId"].ToString();
            if (string.IsNullOrWhiteSpace(id) || recipes.GetById(id) is null)
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            // Recipes made with this one still carry what the own version contained, so an allergen
            // only the original has would be missing there.
            if (commands.DeleteOwnVersion(id) && recipes.HomemadeLinks().Count > 0)
            {
                _ = jobs.EnqueueHomemadeRefresh();
            }

            // The page then shows the original again: that is the confirmation.
            return Results.LocalRedirect($"/recipe/{Uri.EscapeDataString(id)}");
        });

        return app;
    }
}
