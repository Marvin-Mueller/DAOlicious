using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>What the written-version posts need, from the request's services.</summary>
public sealed record VariantServices(
    IRecipeQuery Recipes, RecipeExtrasStore Extras, AudienceResolver Audiences, IImportJobScheduler Jobs, DraftReading Reading);

/// <summary>
/// The written version of an adapted recipe on its page (ADR 0034): ask for
/// it once and review it once. Plain form posts, antiforgery-validated (both bind the form).
/// The swaps always come from the party's adapted view on the server, never from the form, so
/// only keys the page itself derives reach the job queue.
/// </summary>
public static class RecipeVariantEndpoints
{
    /// <summary>Asks for the written version for today's party.</summary>
    public const string RequestPath = "/recipes/version/write";

    /// <summary>The household's one-time answer: <c>answer=ja</c> takes it over, anything else declines.</summary>
    public const string AnswerPath = "/recipes/version/answer";

    /// <summary>How many recent jobs are searched for a running request.</summary>
    private const int RecentJobs = 50;

    /// <summary>Maps the two posts.</summary>
    public static IEndpointRouteBuilder MapRecipeVariantEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(RequestPath, (IFormCollection form, HttpContext ctx, [AsParameters] VariantServices services) =>
            Handle(form, ctx, services, (id, state) =>
            {
                if (state.Step == WrittenVariantStep.CanRequest)
                {
                    _ = services.Jobs.EnqueueVariant(id, state.SwapKey, state.Base);
                }
            }));

        _ = app.MapPost(AnswerPath, (IFormCollection form, HttpContext ctx, [AsParameters] VariantServices services) =>
            Handle(form, ctx, services, (id, state) =>
            {
                // Only the variant the page showed for review: its key must still match.
                if (state.Variant is { } variant && string.Equals(form["key"].ToString(), variant.Key, StringComparison.Ordinal))
                {
                    services.Extras.SetVariantAnswer(id, variant.Key, form["answer"] == "ja");
                }
            }));

        return app;
    }

    private static IResult Handle(IFormCollection form, HttpContext ctx, VariantServices services, Action<string, WrittenVariantState> act)
    {
        var id = form["recipeId"].ToString();
        if (StateFor(id, services.Recipes, services.Extras, services.Audiences.Resolve(ctx), services.Jobs, services.Reading, ctx.RequestServices.CurrentHousehold().Id) is not { } state)
        {
            return Results.LocalRedirect(RecipeListView.Page);
        }

        act(id, state);
        return Results.LocalRedirect(RecipeEndpoints.RecipePath(id) + "#fassung");
    }

    /// <summary>
    /// The written-version state of a recipe for <paramref name="audience"/>, or null when the
    /// recipe is unknown. Reads only stored data (no scoring, no network). Only requests of
    /// <paramref name="householdId"/> count as "being written" (ADR 0036).
    /// </summary>
    public static WrittenVariantState? StateFor(
        string? id, IRecipeQuery recipes, RecipeExtrasStore extras, ActiveAudience audience, IImportJobScheduler jobs, DraftReading reading,
        string householdId)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(reading);
        // Variants are written from the German text (ADR 0008 step 2), so the German base decides:
        // the household's own version where it keeps one, else the original.
        if (string.IsNullOrWhiteSpace(id) || recipes.GetById(id, ContentLanguage.Original) is not { } original)
        {
            return null;
        }

        var settings = audience.Settings;
        var evaluated = original.EvaluatedFor(settings);
        // A written version replaces its lines for the whole table, so it cannot show a portion taken
        // out: while one is picked, the page adapts the recipe line by line, as the shopping list buys it.
        if (SplitLines.Picked(evaluated, audience.People).Count > 0)
        {
            return WrittenVariantState.Nothing;
        }

        var adapted = AdaptedRecipe.For(evaluated);
        var variants = recipes.Variants(id);
        return WrittenVariantState.For(
            id, adapted, variants, v => v.On(original).EvaluatedFor(settings).Verdict,
            extras.Get(id).Variants, jobs.Recent(RecentJobs), householdId, reading.Enabled, WrittenVariants.BaseOf(original, variants));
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

    /// <summary>
    /// The accepted written version the cooking mode shows instead of the adapted
    /// <paramref name="recipe"/>, or null. It has its own steps, so it cannot say when to take a
    /// chosen portion out: with one, the recipe is cooked line by line, as on the recipe page.
    /// </summary>
    public static RecipeDetail? Cooked(IServiceProvider services, RecipeDetail recipe, ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        var recipes = services.GetRequiredService<IRecipeQuery>();
        var household = services.CurrentHousehold();
        return TasteSplits.Picked(recipe, audience.People).Count == 0
            && StateFor(recipe.Id, recipes, household.Extras, audience, services.GetRequiredService<IImportJobScheduler>(),
                services.GetRequiredService<DraftReading>(), household.Id) is { } written
            ? AcceptedVersion(written, recipe.Id, recipes, audience)
            : null;
    }
}
