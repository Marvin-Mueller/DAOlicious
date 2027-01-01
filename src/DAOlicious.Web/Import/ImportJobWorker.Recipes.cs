using DAOlicious.Web.History;

namespace DAOlicious.Web.Import;

/// <summary>Reading a recipe, storing a certain one right away with its note in the history, and the translations that follow.</summary>
public sealed partial class ImportJobWorker
{
    /// <summary>
    /// Reads a recipe and, when the reading is certain (<c>draft_trust.py</c>), stores it right away.
    /// Not one from the camera: a further page can still join it, and a recipe stored from its first
    /// page alone would stay in the list, rated without the foods of the pages after it.
    /// Nor a told one: what a device heard may be wrong, and only the check page asks for the teller and the recording.
    /// </summary>
    private async Task<ImportOutcome> ReadRecipeAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, JobProgress progress, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        var outcome = await ExtractAsync(drafts, importer, id, ct).ConfigureAwait(false);
        if (!outcome.IsSuccess || drafts.ScanBehind(id) is not null || drafts.ToldRecording(id) is not null || drafts.Read(id) is not { Sure: true } draft || !IsNew(scope, job, draft))
        {
            return outcome;
        }

        queue.GoOnSaving(job.Id, new ImportSketch(draft.Title, Steps: draft.Instructions));
        return await importer.SaveDraftAsync(drafts.DraftFileOf(id), job.HouseholdId, progress, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A post added before may have been corrected by the household since: replacing it, or taking
    /// it back afterwards, is for the person to decide.
    /// </summary>
    private static bool IsNew(IServiceScope scope, ImportJob job, RecipeDraft draft) =>
        draft.StoredAs is not { } recipe
        || (scope.ServiceProvider.GetService<Household.SharedRecipes>() is { } shared
            && shared.For(job.HouseholdId ?? Household.HouseholdRegistry.HomeId).Query.GetOriginal(recipe) is null);

    /// <summary>Translates until somebody waits for another job, then goes on behind it.</summary>
    private async Task<ImportOutcome> TranslateAsync(IRecipeImporter importer, CancellationToken ct)
    {
        var interrupted = false;
        var outcome = await queue.RunGivingWayAsync(
            async stop =>
            {
                var result = await importer.TranslateAsync(stop).ConfigureAwait(false);
                interrupted = stop.IsCancellationRequested && !result.IsSuccess;
                return result;
            },
            ct).ConfigureAwait(false);
        if (interrupted && !ct.IsCancellationRequested)
        {
            _ = queue.EnqueueTranslate();
        }

        return outcome;
    }

    /// <summary>
    /// Titles by id of what the job's household has, to tell a new recipe from one read again: only the
    /// new one may be undone. Null when unknown (tests without households, an unreadable DB); then nothing is noted.
    /// </summary>
    private Dictionary<string, string>? RecipesOf(ImportJob job)
    {
        using var scope = scopeFactory.CreateScope();
        var shared = scope.ServiceProvider.GetService<Household.SharedRecipes>();
        if (shared is null)
        {
            return null;
        }

        var recipes = new Recipes.FailSafeRecipeQuery(shared.For(job.HouseholdId ?? Household.HouseholdRegistry.HomeId).Query, logger);
        var known = recipes.Query(new DAOlicious.Data.RecipeFilter(HideRed: false)).ToDictionary(r => r.Id, r => r.Title, StringComparer.Ordinal);
        return recipes.Failed ? null : known;
    }

    /// <summary>The household can undo the new recipe later (docs/features/history.md).</summary>
    private void NoteInHistory(ImportJob job, string recipeId)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var household = scope.ServiceProvider.GetService<Household.HouseholdRegistry>()?.Find(job.HouseholdId ?? Household.HouseholdRegistry.HomeId);
            if (household is not null && RecipesOf(job)?.GetValueOrDefault(recipeId) is { } title)
            {
                _ = household.RecordRecipe(recipeId, title, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The recipe is stored; a full volume only costs its row in the history.
            LogNoteFailed(logger, ex, recipeId);
        }
    }
}
