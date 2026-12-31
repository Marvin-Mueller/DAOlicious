using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Für dieses Rezept nehmen" (docs/features/substitutes.md decision 7): the endpoints that keep
/// another stored substitute of an ingredient for one recipe, or one portion taken out
/// (docs/features/split-portion.md), or go back to the suggestion.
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
        _ = app.MapPost("/recipes/choose-split", ChooseSplit);
        return app;
    }

    /// <summary>
    /// <c>original</c> names the line, with <c>taste=true</c> every line of the choice, which is kept for each
    /// <c>person</c>. Checked against the text the page showed (<c>version</c>): our version carries no split
    /// points; its original does, but there only a taste is said while cooking.
    /// </summary>
    internal static IResult ChooseSplit(IFormCollection form, IRecipeQuery recipes, SubstitutePickStore picks, ProfileStore people)
    {
        var id = form["recipeId"].ToString();
        var version = RecipeVersion.Normalize(form["version"].ToString());
        if (recipes.GetById(id) is not { } kept || RecipeVersionText.Load(recipes, id, null, version) is not { } shown)
        {
            return Results.LocalRedirect(RecipeListView.Page);
        }

        var split = form["split"].ToString() == "true";
        var taste = form["taste"].ToString() == "true";
        string[] originals = [.. form["original"].OfType<string>()];
        if (originals.Length > 0 && originals.All(o => CanSplit(shown, o)))
        {
            if (taste)
            {
                string[] affected = [.. people.GetAll().Select(p => p.Id).Intersect(form["person"].OfType<string>(), StringComparer.Ordinal)];
                picks.SetTaste(id, affected, split);
            }
            else if (kept.Own is null)
            {
                picks.SetSplit(id, originals[0], split);
            }
        }

        // An amount changes in the adapted list, so that one shows; a taste, or a text our version does not have, stays where it was chosen.
        var query = taste || kept.Own is not null ? Components.UI.RecipeAdaptSwitch.Query(form["untranslated"].ToString() == "1", version) : "";
        return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + query + "#" + Anchor);
    }

    /// <summary>
    /// Whether "take one portion out" can be kept for this ingredient of the recipe: every line of
    /// it carries a split point (ADR 0076) and none is load-bearing. A line without a flag counts
    /// too: somebody may just not like it. Who is affected depends on "Today for", so the pick is
    /// kept for the line and applies whenever the table allows a split.
    /// </summary>
    internal static bool CanSplit(RecipeDetail recipe, string original)
    {
        var lines = original.Length == 0 ? [] : recipe.Ingredients.Where(l => string.Equals(l.CanonicalName, original, StringComparison.OrdinalIgnoreCase)).ToList();
        return lines.Count > 0 && lines.All(l => l.Split is not null && !string.Equals(l.Role, nameof(StructuralRole.Defining), StringComparison.OrdinalIgnoreCase));
    }
}
