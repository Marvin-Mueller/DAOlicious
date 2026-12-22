using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Für dieses Rezept nehmen" (docs/features/substitutes.md decision 7): the endpoints that keep
/// another stored substitute of an ingredient for one recipe, or one portion taken out
/// (docs/plans/split-portion.md stage 2b), or go back to the suggestion.
/// </summary>
public static class SubstitutePicking
{
    /// <summary>Anchor of the "why" rows on the recipe page, where the picked substitute shows.</summary>
    public const string Anchor = RecipeSections.Verdict;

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
        _ = app.MapPost("/recipes/choose-split", (IFormCollection form, IRecipeQuery recipes, SubstitutePickStore picks) =>
            SubstituteWorked.PostForRecipe(form, recipes, Anchor, (id, recipe, original, _) =>
            {
                if (CanSplit(recipe, original))
                {
                    picks.SetSplit(id, original, form["split"].ToString() == "true");
                }
            }));
        return app;
    }

    /// <summary>
    /// Whether "take one portion out" can be kept for this ingredient of the recipe: it is a flag of
    /// the recipe and every line of it carries a split point (ADR 0076). Who is affected depends on
    /// "Today for", so the pick is kept for the line and applies whenever the table allows a split.
    /// </summary>
    internal static bool CanSplit(RecipeDetail recipe, string original)
    {
        var flag = recipe.Flags.FirstOrDefault(f => string.Equals(SubstituteRanking.OriginalKey(f), original, StringComparison.OrdinalIgnoreCase));
        if (flag?.CanonicalName is not { Length: > 0 } name)
        {
            return false;
        }

        var lines = recipe.Ingredients.Where(l => string.Equals(l.CanonicalName, name, StringComparison.OrdinalIgnoreCase)).ToList();
        return lines.Count > 0 && lines.All(l => l.Split is not null);
    }
}
