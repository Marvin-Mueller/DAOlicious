using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// "Rezept daraus entwerfen" in the recipe list's empty state (docs/features/leftovers.md): stores the
/// words and the party's restriction keys as a draft request and queues the same reading job
/// as a photo import. The LLM call runs in the Python ingest, never here.
/// </summary>
public static class LeftoverDraftEndpoints
{
    /// <summary>Address of the form post.</summary>
    public const string Path = "/recipes/draft";

    /// <summary>Maps the endpoint (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapLeftoverDraftEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (
            [FromForm(Name = RecipeListView.HaveParam)] string[]? words,
            [FromForm] string? back,
            HttpContext ctx,
            DraftStore drafts,
            DraftReading reading,
            AudienceResolver audiences,
            IImportJobScheduler jobs) =>
        {
            IReadOnlyList<string> clean = [.. TasteRule.Clean(words ?? []).Take(RecipeListView.MaxHaveWords)];
            // Back to the list as it was (filters kept); only a local path, never another site.
            var list = string.IsNullOrEmpty(back)
                ? new RecipeListView { Have = clean.Count == 0 ? null : clean }.Url()
                : ProfileEndpoints.SafeReturnUrl(back);
            if (!reading.Enabled || clean.Count == 0)
            {
                return Results.LocalRedirect(list);
            }

            var party = audiences.Resolve(ctx);
            var id = drafts.CreateGenerated(LeftoverDraftRequest.For(clean, party.Settings, party.Headcount), list);
            return id is null
                ? Results.LocalRedirect(list)
                : Results.Redirect(ImportActivity.StatusHref(jobs.RunInBackground(jobs.EnqueueExtractDraft(id))));
        });
        return app;
    }
}
