using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>
/// Whether a draft is busy being saved, from the in-memory job queue. A draft with a save job
/// queued or running is neither listed as open nor discarded: deleting its folder mid-save
/// would leave the job without its <c>draft.json</c>.
/// </summary>
public static class DraftSaving
{
    /// <summary>True while a save job for <paramref name="draftId"/> is queued or running.</summary>
    public static bool IsSaving(this IImportJobScheduler jobs, string draftId)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return jobs.SaveJobOf(draftId) is not null;
    }

    /// <summary>
    /// Where a version of a missed dish leads once it is saved (its recipe) or being saved (the
    /// job); null while it can still be saved, and for every other draft. Saving it again would
    /// put an old text over the recipe and count its version twice (docs/features/bring-back.md).
    /// </summary>
    public static string? ComebackSavedAt(this IImportJobScheduler jobs, DraftStore drafts, string draftId)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(drafts);
        return drafts.Comeback(draftId) is null
            ? null
            : (jobs.SaveJobOf(draftId), drafts.IsSaved(draftId), drafts.SavedAs(draftId)) switch
            {
                ({ } job, _, _) => $"/import/status/{job.Id}",
                (_, false, _) => null,
                (_, _, { } recipe) => ComebackEndpoints.PageOf(recipe),
                _ => RecipeListView.Page,
            };
    }

    /// <summary>Open drafts without the ones being saved right now.</summary>
    public static IReadOnlyList<OpenDraft> OpenDrafts(this IImportJobScheduler jobs, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        return [.. drafts.Open().Where(d => !jobs.IsSaving(d.Id))];
    }

    /// <summary>
    /// Deletes a draft from the open list. Refuses (returns false) drafts that are being
    /// saved or were saved already, and invalid ids.
    /// </summary>
    public static bool TryDiscard(this IImportJobScheduler jobs, DraftStore drafts, string? id)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        if (!DraftStore.IsValidId(id) || drafts.IsSaved(id!) || jobs.IsSaving(id!))
        {
            return false;
        }

        drafts.Delete(id!);
        // Also a reading that failed: with its draft gone, the round button has nothing to lead to.
        ImportActivity.SeeDraft(jobs, id!, null);
        return true;
    }

    /// <summary>True while <paramref name="draftId"/> waits to be read or is being read.</summary>
    public static bool IsReading(this IImportJobScheduler jobs, string draftId)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return jobs.Recent(int.MaxValue).Any(job =>
            job is { Kind: ImportJobKind.ExtractDraft, State: ImportJobState.Queued or ImportJobState.Running }
            && job.DraftId == draftId);
    }

    private static ImportJob? SaveJobOf(this IImportJobScheduler jobs, string draftId) =>
        jobs.Recent(int.MaxValue).FirstOrDefault(job =>
            job is { Kind: ImportJobKind.SaveDraft, State: ImportJobState.Queued or ImportJobState.Running }
            && job.DraftId == draftId);
}
