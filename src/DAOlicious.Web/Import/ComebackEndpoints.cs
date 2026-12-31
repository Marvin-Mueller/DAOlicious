using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// Bringing back a missed dish (docs/features/bring-back.md): the first version from its name,
/// the next one from what was missing, and going back to an earlier one. The endpoints only
/// store a request and queue the ingest job; nothing is written or rated here (ADR 0001).
/// </summary>
public static class ComebackEndpoints
{
    /// <summary>Starts a dish: by name, or from a recipe that does not fit.</summary>
    public const string StartPath = "/recipes/bring-back";

    /// <summary>What the cooked version lacked, or that it tastes like it used to.</summary>
    public const string AnswerPath = "/recipes/bring-back/answer";

    /// <summary>Makes an earlier version the newest one.</summary>
    public const string AgainPath = "/recipes/bring-back/again";

    /// <summary>The answer that ends the improving.</summary>
    public const string LikeBefore = "like-before";

    /// <summary>Id of the section on the recipe page.</summary>
    public const string SectionId = "versions";

    /// <summary>Maps the endpoints (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapComebackEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(StartPath, Start);
        _ = app.MapPost(AnswerPath, Answer);
        _ = app.MapPost(AgainPath, Again);
        return app;
    }

    private static IResult Start(
        [FromForm] string? dish, [FromForm] string? recipeId, [FromForm] string? back, HttpContext ctx,
        DraftStore drafts, DraftReading reading, AudienceResolver audiences, IRecipeQuery recipes, IImportJobScheduler jobs)
    {
        var list = ProfileEndpoints.SafeReturnUrl(back);
        // The German text: the ingest writes German lines.
        var like = string.IsNullOrWhiteSpace(recipeId) ? null : recipes.GetOriginal(recipeId);
        if (!reading.Enabled || ComebackDish.CleanDish(like?.Title ?? dish) is not { } name)
        {
            return Results.LocalRedirect(list);
        }

        var party = audiences.Resolve(ctx);
        var request = new ComebackRequest(
            name, LeftoverDraftRequest.AvoidOf(party.Settings), LeftoverDraftRequest.ServingsFor(party.Headcount),
            like is null ? null : [.. like.Ingredients.Select(i => i.RawText)]);
        return Queue(drafts.CreateComeback(request, new ComebackDraft(name), list), list, jobs);
    }

    private static IResult Answer(
        [FromForm] string? recipeId, [FromForm] string[]? missing, [FromForm] string? note, [FromForm] string? answer, HttpContext ctx,
        DraftStore drafts, DraftReading reading, AudienceResolver audiences, IRecipeQuery recipes, RecipeExtrasStore extras, IImportJobScheduler jobs)
    {
        if (Current(recipeId, recipes, extras) is not var (recipe, dish))
        {
            return Results.LocalRedirect(RecipeListView.Page);
        }

        var page = PageOf(recipe.Id);
        if (answer == LikeBefore)
        {
            extras.SetComeback(recipe.Id, dish with { LikeBefore = audiences.Today() });
            return Results.LocalRedirect(page);
        }

        if (!reading.Enabled)
        {
            return Results.LocalRedirect(page);
        }

        var party = audiences.Resolve(ctx);
        var cooked = VersionOf(recipe, audiences.Today()) with
        {
            Number = dish.Current,
            Missing = ComebackMissing.Clean(missing),
            Note = ComebackVersion.Clean(note, ComebackVersion.MaxNoteLength),
        };
        var request = new ComebackRequest(
            dish.Dish, LeftoverDraftRequest.AvoidOf(party.Settings), recipe.Servings ?? LeftoverDraftRequest.ServingsFor(party.Headcount),
            Previous: cooked, Earlier: dish.Earlier);
        return Queue(drafts.CreateComeback(request, new ComebackDraft(dish.Dish, recipe.Id, cooked), page), page, jobs);
    }

    private static IResult Again(
        [FromForm] string? recipeId, [FromForm] int number,
        DraftStore drafts, AudienceResolver audiences, IRecipeQuery recipes, RecipeExtrasStore extras, IImportJobScheduler jobs)
    {
        if (Current(recipeId, recipes, extras) is not var (recipe, dish))
        {
            return Results.LocalRedirect(RecipeListView.Page);
        }

        if (dish.Earlier?.FirstOrDefault(v => v.Number == number) is not { } version)
        {
            return Results.LocalRedirect(PageOf(recipe.Id));
        }

        // Another household has the recipe too: its text stays, the version becomes a recipe of its own.
        var shared = recipes.IsShared(recipe.Id);
        var replaced = VersionOf(recipe, audiences.Today());
        if (!shared)
        {
            extras.KeepStepPhotos(recipe.Id, version.Instructions.Count);
        }

        var edit = new RecipeEdit(
            shared ? string.Empty : recipe.Id, version.Title, version.Ingredients, version.Instructions, version.PrepTimeMinutes, version.CookTimeMinutes,
            null, version.TotalTimeMinutes, null, version.Servings);
        var draft = drafts.CreateComebackAgain(edit, shared
            ? new ComebackDraft(dish.Dish, Continues: dish.Next(replaced))
            : new ComebackDraft(dish.Dish, recipe.Id, replaced));
        return Results.LocalRedirect($"/import/status/{jobs.EnqueueSaveDraft(draft).Id}");
    }

    /// <summary>The recipe's text now, as the version a newer one replaces (its number comes with <see cref="ComebackDish.Next"/>).</summary>
    public static ComebackVersion VersionOf(RecipeDetail recipe, DateOnly on)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return new(0, on, recipe.Title, [.. recipe.Ingredients.Select(i => i.RawText)], recipe.Instructions,
            recipe.PrepTimeMinutes, recipe.CookTimeMinutes, recipe.TotalTimeMinutes, recipe.Servings);
    }

    /// <summary>The section's address on the recipe page.</summary>
    public static string PageOf(string recipeId) => $"/recipe/{Uri.EscapeDataString(recipeId)}#{SectionId}";

    private static (RecipeDetail Recipe, ComebackDish Dish)? Current(string? id, IRecipeQuery recipes, RecipeExtrasStore extras) =>
        !string.IsNullOrWhiteSpace(id) && recipes.GetOriginal(id) is { } recipe
            && extras.Get(id) is { DeletedAt: null, Comeback: { } dish } ? (recipe, dish) : null;

    private static IResult Queue(string? draftId, string back, IImportJobScheduler jobs) =>
        Results.LocalRedirect(draftId is null ? back : ImportActivity.StatusHref(jobs.RunInBackground(jobs.EnqueueExtractDraft(draftId))));
}
