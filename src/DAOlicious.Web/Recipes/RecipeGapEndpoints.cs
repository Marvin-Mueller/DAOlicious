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
    public const string TolerantPath = "/rezept/luecke/vertraegt";

    /// <summary>Query parameter after a save: the id of the person whose list changed.</summary>
    public const string PersonParam = "vertraegt";

    /// <summary>Query parameter after a save: the name of the line as shown.</summary>
    public const string NameParam = "zutat";

    /// <summary>Maps <c>POST /rezept/luecke/vertraegt</c>.</summary>
    public static IEndpointRouteBuilder MapRecipeGapEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(TolerantPath, (IFormCollection form, IRecipeQuery recipes, ProfileStore people) =>
        {
            var id = form["recipeId"].ToString();
            if (recipes.GetById(id) is not { } recipe)
            {
                return Results.LocalRedirect("/");
            }

            var back = RecipeEndpoints.RecipePath(id) + "#" + RecipeSections.Verdict;
            if (people.Find(form["personId"].ToString()) is not { } person
                || Offered(recipe.Flags, person.Settings, form["word"].ToString()) is not { } flag)
            {
                return Results.LocalRedirect(back);
            }

            // Read and write under the store lock (no lost update); a rename in between wins.
            var saved = people.SaveIf(
                all => all.Any(p => p.Id == person.Id && p.Name == person.Name),
                person.Id, person.Name, settings => ToleranceSuspects.NoteTolerated(settings, [flag.CanonicalName]));
            return saved is null
                ? Results.LocalRedirect(back)
                : Results.LocalRedirect(
                    $"{RecipeEndpoints.RecipePath(id)}?{PersonParam}={Uri.EscapeDataString(person.Id)}&{NameParam}={Uri.EscapeDataString(flag.DisplayName.Trim())}#{RecipeSections.Verdict}");
        });

        return app;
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
