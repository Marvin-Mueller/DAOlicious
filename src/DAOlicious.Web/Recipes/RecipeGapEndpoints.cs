using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// "Vertrage ich" right in the "Why?" row of lines no list knows (docs/features/unknown-lines.md):
/// one tap puts the line onto the person's "tolerates" list, so it is no longer a gap for them.
/// </summary>
public static class RecipeGapEndpoints
{
    /// <summary>Form target of the tolerated chips under "Why?".</summary>
    public const string TolerantPath = "/recipes/gap/tolerates";

    /// <summary>Query parameter after a save: the id of the person whose list changed.</summary>
    public const string PersonParam = "tolerates";

    /// <summary>Query parameter after a save: the name of the line as shown.</summary>
    public const string NameParam = "ingredient";

    /// <summary>Maps <c>POST /recipes/gap/tolerates</c>.</summary>
    public static IEndpointRouteBuilder MapRecipeGapEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(TolerantPath, (IFormCollection form, IRecipeQuery recipes, ProfileStore people) =>
            Results.LocalRedirect(Tolerate(form, recipes, people)));

        return app;
    }

    /// <summary>
    /// Notes the tapped line and says where to go back: the recipe with a confirmation, the recipe
    /// as it was when nothing fits (unknown person, no gap for them), the list without a recipe.
    /// </summary>
    private static string Tolerate(IFormCollection form, IRecipeQuery recipes, ProfileStore people)
    {
        var id = form["recipeId"].ToString();
        var recipe = recipes.GetById(id);
        var person = people.Find(form["personId"].ToString());
        var flag = recipe is null || person is null ? null : Offered(recipe.Flags, person.Settings, form["word"].ToString());
        var page = RecipeEndpoints.RecipePath(id);
        if (recipe is null)
        {
            return RecipeListView.Page;
        }

        // Read and write under the store lock (no lost update); a rename in between wins.
        var saved = person is null || flag is null
            ? null
            : people.SaveIf(
                all => all.Any(p => p.Id == person.Id && p.Name == person.Name),
                person.Id, person.Name, settings => ToleranceSuspects.NoteTolerated(settings, [flag.CanonicalName]));
        return saved is null || flag is null
            ? $"{page}#{RecipeSections.Verdict}"
            : $"{page}?{PersonParam}={Uri.EscapeDataString(saved.Id)}&{NameParam}={Uri.EscapeDataString(flag.DisplayName.Trim())}#{RecipeSections.Verdict}";
    }

    /// <summary>
    /// The gap flag of the recipe the chip stands for: only a line whose gap counts for this
    /// person right now and that has a canonical name (the word the profile stores).
    /// </summary>
    public static FlaggedIngredientDto? Offered(IReadOnlyList<FlaggedIngredientDto> flags, IntoleranceSettings settings, string? word) =>
        string.IsNullOrWhiteSpace(word)
            ? null
            : flags.FirstOrDefault(f => f.Gap is not null
                && string.Equals(f.CanonicalName, word, StringComparison.OrdinalIgnoreCase)
                && KnowledgeGapRule.Counts(RecipeEvaluation.ToDomain(f), settings));
}
