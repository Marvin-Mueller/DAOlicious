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
    /// Maps <c>POST /recipes/choose-substitute</c>: <c>recipeId</c>, <c>original</c> (canonical name)
    /// and <c>substitute</c> (German name; empty = back to the suggestion). Only a stored
    /// substitute of an ingredient of the recipe is kept.
    /// </summary>
    public static IEndpointRouteBuilder MapSubstitutePick(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/recipes/choose-substitute", (IFormCollection form, IRecipeQuery recipes, SubstitutePickStore picks) =>
            SubstituteWorked.PostForRecipe(form, recipes, Anchor, (id, recipe, original, substitute) =>
            {
                if (substitute.Length == 0
                    ? recipe.Flags.Any(f => string.Equals(SubstituteRanking.OriginalKey(f), original, StringComparison.OrdinalIgnoreCase))
                    : SubstituteWorked.Belongs(recipe, original, substitute))
                {
                    _ = picks.Set(id, original, substitute);
                }
            }));
        return app;
    }
}
