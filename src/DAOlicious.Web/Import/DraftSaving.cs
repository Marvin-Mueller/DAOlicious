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
        return jobs.Recent(int.MaxValue).Any(job =>
            job is { Kind: ImportJobKind.SaveDraft, State: ImportJobState.Queued or ImportJobState.Running }
            && job.DraftId == draftId);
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
        return true;
    }
}
