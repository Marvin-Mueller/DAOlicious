namespace DAOlicious.Web.Import;

/// <summary>What an import job does.</summary>
public enum ImportJobKind
{
    /// <summary>Import (or re-import) a single recipe URL.</summary>
    Recipe = 0,

    /// <summary>Re-import every recipe stored in the database.</summary>
    RefreshAll = 1,

    /// <summary>Read a photo, PDF, text or social post into a draft (Claude, ADR 0011).</summary>
    ExtractDraft = 2,

    /// <summary>Rate and store a draft the person has checked.</summary>
    SaveDraft = 3,

    /// <summary>
    /// Bring stored ratings up to date after an update: re-rates only rows rated with
    /// older rules, from their stored lines (no fetching). Started by the app itself.
    /// </summary>
    Reevaluate = 4,
}

/// <summary>Lifecycle state of an import job.</summary>
public enum ImportJobState
{
    /// <summary>Waiting in the queue.</summary>
    Queued = 0,

    /// <summary>The Python pipeline is running for this job.</summary>
    Running = 1,

    /// <summary>Finished; <see cref="ImportJob.Outcome"/> is a success.</summary>
    Succeeded = 2,

    /// <summary>Finished; <see cref="ImportJob.Outcome"/> describes the failure.</summary>
    Failed = 3,
}

/// <summary>
/// Immutable snapshot of a background import job. The queue replaces the
/// snapshot on every state change, so readers never see a half-updated job.
/// </summary>
public sealed record ImportJob(
    Guid Id,
    ImportJobKind Kind,
    string? Url,
    ImportJobState State,
    DateTimeOffset EnqueuedAt,
    DateTimeOffset? StartedAt = null,
    DateTimeOffset? FinishedAt = null,
    ImportProgress? Progress = null,
    ImportOutcome? Outcome = null,
    string? DraftId = null)
{
    /// <summary>
    /// Stable recipe ID derived from <see cref="Url"/> (for example
    /// <c>chefkoch-123</c>), or null for refresh-all jobs.
    /// </summary>
    public string? RecipeId => Outcome?.RecipeId ?? RecipeImportHelper.RecipeIdFromAddress(Url);

    /// <summary>True once the job has succeeded or failed.</summary>
    public bool IsFinished => State is ImportJobState.Succeeded or ImportJobState.Failed;
}
