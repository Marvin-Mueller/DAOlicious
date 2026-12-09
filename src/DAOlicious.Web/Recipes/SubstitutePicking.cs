using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Für dieses Rezept nehmen" (docs/features/substitutes.md decision 7): the endpoint that keeps
/// another stored substitute of an ingredient for one recipe, or goes back to the suggestion.
/// </summary>
public static class SubstitutePicking
{
    /// <summary>Anchor of the "why" rows on the recipe page, where the picked substitute shows.</summary>
    public const string Anchor = "warum";

    /// <summary>
    /// Maps <c>POST /rezept/ersatz-waehlen</c>: <c>recipeId</c>, <c>original</c> (canonical name)
    /// and <c>substitute</c> (German name; empty = back to the suggestion). Only a stored
    /// substitute of an ingredient of the recipe is kept.
    /// </summary>
    public static IEndpointRouteBuilder MapSubstitutePick(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/rezept/ersatz-waehlen", (IFormCollection form, IRecipeQuery recipes, SubstitutePickStore picks) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is not { } recipe)
            {
                return Results.LocalRedirect("/");
            }

            var original = form["original"].ToString();
            var substitute = form["substitute"].ToString().Trim();
            if (substitute.Length == 0
                ? recipe.Flags.Any(f => string.Equals(SubstituteRanking.OriginalKey(f), original, StringComparison.OrdinalIgnoreCase))
                : SubstituteWorked.Belongs(recipe, original, substitute))
            {
                _ = picks.Set(id, original, substitute);
            }

            return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + "#" + Anchor);
        });
        return app;
    }
}
