using DAOlicious.Data;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Selbst gemacht für …" on an own recipe (ADR 0073): set or remove what it stands for. Plain
/// form posts; the job rates the household's recipes with the link, and the page says so until
/// it is done. Only a recipe the household sees can be linked.
/// </summary>
public static class HomemadeEndpoints
{
    /// <summary>Uses the recipe for an ingredient (<c>ingredient</c> from a chip, or the typed <c>other</c>).</summary>
    public const string LinkPath = "/recipes/homemade/link";

    /// <summary>Rates the ingredient as bought again.</summary>
    public const string UnlinkPath = "/recipes/homemade/unlink";

    /// <summary>Maps both posts; called from <see cref="RecipeEndpoints.MapRecipeEndpoints"/>.</summary>
    internal static IEndpointRouteBuilder MapHomemadeEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(LinkPath, (IFormCollection form, IRecipeQuery recipes, RecipeExtrasStore extras, IImportJobScheduler jobs) =>
        {
            var id = form["recipeId"].ToString();
            if (string.IsNullOrWhiteSpace(id) || recipes.GetById(id) is null || extras.DeletedIds().Contains(id))
            {
                return Results.LocalRedirect(RecipeListView.Page);
            }

            if (Ingredient(form) is { } ingredient)
            {
                _ = jobs.EnqueueHomemade(ingredient, id);
            }

            // From a substitute sheet the person stays on the recipe they are reading.
            var from = form["from"].ToString();
            return Results.LocalRedirect(RecipeEndpoints.RecipePath(from.Length > 0 && recipes.GetById(from) is not null ? from : id));
        });

        _ = app.MapPost(UnlinkPath, (IFormCollection form, HomemadeView homemade, IImportJobScheduler jobs) =>
        {
            var id = form["recipeId"].ToString();
            // Only a link of this recipe: the form names the ingredient, the stored link decides.
            if (homemade.For(form["ingredient"].ToString()) is { } link && string.Equals(link.RecipeId, id, StringComparison.Ordinal))
            {
                _ = jobs.EnqueueHomemade(link.CanonicalName, null);
            }

            return string.IsNullOrWhiteSpace(id) ? Results.LocalRedirect(RecipeListView.Page) : Results.LocalRedirect(RecipeEndpoints.RecipePath(id));
        });

        return app;
    }

    /// <summary>
    /// Queues removing every link of the own recipe <paramref name="recipeId"/>: called before it
    /// moves to the trash, because the ingest does not know the web's trash and would keep rating
    /// the other recipes with it, while the page could no longer show or undo the link.
    /// </summary>
    internal static void UnlinkAll(HomemadeView homemade, IImportJobScheduler jobs, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(homemade);
        ArgumentNullException.ThrowIfNull(jobs);
        foreach (var link in homemade.Of(recipeId))
        {
            _ = jobs.EnqueueHomemade(link.CanonicalName, null);
        }
    }

    /// <summary>The typed name before the chip, spaces collapsed; null when neither is a usable name.</summary>
    internal static string? Ingredient(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        var typed = Clean(form["other"].ToString());
        var name = typed.Length > 0 ? typed : Clean(form["ingredient"].ToString());
        return name.Length is 0 or > PythonRecipeImporter.MaxIngredientLength || name[0] == '-' || name.Any(char.IsControl) ? null : name;
    }

    private static string Clean(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
