using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The written version of an adapted recipe on its page (wish 15c stage 2, ADR 0034): ask for
/// it once and review it once. Plain form posts, antiforgery-validated (both bind the form).
/// The swaps always come from the party's adapted view on the server, never from the form, so
/// only keys the page itself derives reach the job queue.
/// </summary>
public static class RecipeVariantEndpoints
{
    /// <summary>Asks for the written version for today's party.</summary>
    public const string RequestPath = "/rezept/fassung/schreiben";

    /// <summary>The household's one-time answer: <c>answer=ja</c> takes it over, anything else declines.</summary>
    public const string AnswerPath = "/rezept/fassung/antwort";

    /// <summary>How many recent jobs are searched for a running request.</summary>
    private const int RecentJobs = 50;

    /// <summary>Maps the two posts.</summary>
    public static IEndpointRouteBuilder MapRecipeVariantEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(RequestPath, (IFormCollection form, HttpContext ctx, IRecipeQuery recipes, RecipeExtrasStore extras,
            AudienceResolver audiences, IImportJobScheduler jobs, DraftReading reading) =>
        {
            var id = form["recipeId"].ToString();
            var state = StateFor(id, recipes, extras, audiences.Resolve(ctx), jobs, reading);
            if (state is null)
            {
                return Results.LocalRedirect("/");
            }

            if (state.Step == WrittenVariantStep.CanRequest)
            {
                _ = jobs.EnqueueVariant(id, state.SwapKey);
            }

            return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + "#fassung");
        });

        _ = app.MapPost(AnswerPath, (IFormCollection form, HttpContext ctx, IRecipeQuery recipes, RecipeExtrasStore extras,
            AudienceResolver audiences, IImportJobScheduler jobs, DraftReading reading) =>
        {
            var id = form["recipeId"].ToString();
            var state = StateFor(id, recipes, extras, audiences.Resolve(ctx), jobs, reading);
            if (state is null)
            {
                return Results.LocalRedirect("/");
            }

            // Only the variant the page showed for review: its key must still match.
            if (state.Variant is { } variant && string.Equals(form["key"].ToString(), variant.Key, StringComparison.Ordinal))
            {
                extras.SetVariantAnswer(id, variant.Key, form["answer"] == "ja");
            }

            return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + "#fassung");
        });

        return app;
    }

    /// <summary>
    /// The written-version state of a recipe for <paramref name="audience"/>, or null when the
    /// recipe is unknown. Reads only stored data (no scoring, no network).
    /// </summary>
    public static WrittenVariantState? StateFor(
        string? id, IRecipeQuery recipes, RecipeExtrasStore extras, ActiveAudience audience, IImportJobScheduler jobs, DraftReading reading)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(reading);
        // Variants are written from the German text (ADR 0008 step 2), so the original decides.
        if (string.IsNullOrWhiteSpace(id) || recipes.GetById(id, ContentLanguage.Original) is not { } original)
        {
            return null;
        }

        var settings = audience.Settings;
        var adapted = AdaptedRecipe.For(original.EvaluatedFor(settings));
        return WrittenVariantState.For(
            id, adapted, recipes.Variants(id), v => v.On(original).EvaluatedFor(settings).Verdict,
            extras.Get(id).Variants, jobs.Recent(RecentJobs), reading.Enabled);
    }

    /// <summary>
    /// The accepted written version of <paramref name="state"/>, evaluated for
    /// <paramref name="audience"/>, ready for the recipe page and cooking mode; null when none
    /// was accepted. Variant texts are German, so the German original carries id, title and image.
    /// </summary>
    public static RecipeDetail? AcceptedVersion(WrittenVariantState state, string id, IRecipeQuery recipes, ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(audience);
        return state is { Step: WrittenVariantStep.Accepted, Variant: { } variant }
            && recipes.GetById(id, ContentLanguage.Original) is { } original
            ? variant.On(original).EvaluatedFor(audience.Settings)
            : null;
    }
}
