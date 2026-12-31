namespace DAOlicious.Web.Import;

/// <summary>Reading a recipe, storing a certain one right away, and the translations that follow.</summary>
public sealed partial class ImportJobWorker
{
    /// <summary>
    /// Reads a recipe and, when the reading is certain (<c>draft_trust.py</c>), stores it right away.
    /// Not one from the camera: a further page can still join it, and a recipe stored from its first
    /// page alone would stay in the list, rated without the foods of the pages after it.
    /// </summary>
    private async Task<ImportOutcome> ReadRecipeAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, JobProgress progress, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        var outcome = await ExtractAsync(drafts, importer, id, ct).ConfigureAwait(false);
        if (!outcome.IsSuccess || drafts.ScanBehind(id) is not null || drafts.Read(id) is not { Sure: true } draft || !IsNew(scope, job, draft))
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
}
