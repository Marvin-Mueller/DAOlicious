using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;

namespace DAOlicious.Web.Recipes;

/// <summary>One "Hat's geklappt?" row: a substitute the party cooks with, or one the household answered for this recipe.</summary>
/// <param name="Original">Canonical name of the replaced ingredient (the stored key).</param>
/// <param name="Substitute">German name of the substitute (the stored key).</param>
/// <param name="OriginalShown">The ingredient in the shown language.</param>
/// <param name="SubstituteShown">The substitute in the shown language.</param>
/// <param name="Answer">The latest answer for this recipe, or null.</param>
public sealed record SubstituteWorkedRow(string Original, string Substitute, string OriginalShown, string SubstituteShown, SubstituteAnswer? Answer);

/// <summary>
/// "Hat der Ersatz geklappt?" (docs/features/substitutes.md decision 3): the endpoint and the rows of the
/// question. Rows are the substitutes the party uses for this recipe now, plus those the household
/// already answered for it (after a "no" the next substitute takes over, the answer stays visible).
/// </summary>
public static class SubstituteWorked
{
    /// <summary>Anchor of the section on the recipe page.</summary>
    public const string Anchor = "ersatz-geklappt";

    /// <summary>The rows, in the order of the recipe's flags.</summary>
    /// <param name="german">The recipe as read in German (the stored keys), household order applied.</param>
    /// <param name="shown">The same recipe in the shown language.</param>
    /// <param name="audience">The party cooking.</param>
    /// <param name="answers">The household's answers for this recipe.</param>
    public static IReadOnlyList<SubstituteWorkedRow> Rows(
        RecipeDetail german, RecipeDetail shown, IReadOnlyList<IntoleranceSettings> audience, IReadOnlyList<SubstituteAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(german);
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(answers);

        var chosen = RecipeEvaluation.ChosenCandidates(german.Flags, audience);
        List<SubstituteWorkedRow> rows = [];
        for (var i = 0; i < german.Flags.Count; i++)
        {
            var flag = german.Flags[i];
            var candidates = Candidates(flag);
            var shownFlag = i < shown.Flags.Count ? shown.Flags[i] : flag;
            var shownCandidates = Candidates(shownFlag);
            var original = SubstituteRanking.OriginalKey(flag);
            for (var c = 0; c < candidates.Count; c++)
            {
                var substitute = candidates[c].ToDisplay;
                var answer = answers
                    .Where(a => Same(a.Original, original) && Same(a.Substitute, substitute))
                    .OrderBy(a => a.On)
                    .LastOrDefault();
                if (chosen[i] != c && answer is null)
                {
                    continue;
                }

                var substituteShown = c < shownCandidates.Count ? shownCandidates[c].ToDisplay : substitute;
                rows.Add(new SubstituteWorkedRow(original, substitute, shownFlag.DisplayName, substituteShown, answer));
            }
        }

        return rows;
    }

    /// <summary>True when <paramref name="substitute"/> is a stored substitute of an ingredient of the recipe.</summary>
    public static bool Belongs(RecipeDetail german, string original, string substitute)
    {
        ArgumentNullException.ThrowIfNull(german);
        return german.Flags.Any(f => Same(SubstituteRanking.OriginalKey(f), original)
            && Candidates(f).Any(c => Same(c.ToDisplay, substitute)));
    }

    /// <summary>Maps <c>POST /recipes/substitute-worked</c>: stores "yes" or "no" for a substitute of a recipe.</summary>
    public static IEndpointRouteBuilder MapSubstituteWorked(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/recipes/substitute-worked", (HttpRequest request, IFormCollection form, IRecipeQuery recipes, SubstituteExperienceStore experience, AudienceResolver audiences, TimeProvider time) =>
        {
            var stored = false;
            var plain = PostForRecipe(form, recipes, Anchor, (id, recipe, original, substitute) =>
            {
                if (form["worked"].ToString() is "true" or "false" && Belongs(recipe, original, substitute))
                {
                    var on = audiences.LocalDate(InstantReplayMiddleware.TappedAt(request, time.GetUtcNow()));
                    stored = experience.Set(original, substitute, id, on, form["worked"] == "true");
                }
            });
            return InstantResults.Done(request, stored, plain);
        });
        return app;
    }

    /// <summary>
    /// The shared frame of the substitute form posts: reads <c>recipeId</c>, <c>original</c> and
    /// <c>substitute</c>, hands them to <paramref name="store"/> when the recipe exists, and goes
    /// back to the recipe page at <paramref name="anchor"/> (home when the recipe is gone).
    /// </summary>
    internal static IResult PostForRecipe(
        IFormCollection form, IRecipeQuery recipes, string anchor, Action<string, RecipeDetail, string, string> store)
    {
        var id = form["recipeId"].ToString();
        if (recipes.GetById(id) is not { } recipe)
        {
            return Results.LocalRedirect(RecipeListView.Page);
        }

        store(id, recipe, form["original"].ToString(), form["substitute"].ToString().Trim());
        return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + "#" + anchor);
    }

    private static IReadOnlyList<SubstitutionDto> Candidates(FlaggedIngredientDto flag) =>
        flag.Alternatives is { Count: > 0 } all ? all : Single(flag.SuggestedSubstitution);

    private static IReadOnlyList<SubstitutionDto> Single(SubstitutionDto? one) => one is null ? [] : [one];

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
