using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Unsere Fassung löschen" (wish 43b, docs/features/our-version.md): removes the household's own
/// version, so the original shows again. A user action that rates nothing (ADR 0013).
/// </summary>
public static class OwnVersionEndpoints
{
    /// <summary>Path of the delete post.</summary>
    public const string DeletePath = "/rezept/unsere-fassung/loeschen";

    /// <summary>Maps the route; called from <see cref="RecipeEndpoints.MapRecipeEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapOwnVersionEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(DeletePath, (IFormCollection form, IRecipeQuery recipes, IRecipeCommands commands) =>
        {
            var id = form["recipeId"].ToString();
            if (string.IsNullOrWhiteSpace(id) || recipes.GetById(id) is null)
            {
                return Results.LocalRedirect("/");
            }

            // The page then shows the original again: that is the confirmation.
            _ = commands.DeleteOwnVersion(id);
            return Results.LocalRedirect($"/recipe/{Uri.EscapeDataString(id)}");
        });

        return app;
    }
}
