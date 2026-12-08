using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Hosted background service that runs queued import jobs one at a time by
/// delegating to <see cref="IRecipeImporter"/> (the Python ingest pipeline).
///
/// This keeps the expensive ingest step out of the request path: a page or API
/// call only enqueues, and the worker does the slow part in the background.
/// </summary>
public sealed partial class ImportJobWorker(
    ImportJobScheduler queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ImportJobWorker> logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Import job {JobId} ({Kind}) finished: {State}")]
    private static partial void LogJobFinished(ILogger logger, Guid jobId, ImportJobKind kind, ImportJobState state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not mark draft {DraftId} as saved")]
    private static partial void LogMarkFailed(ILogger logger, Exception ex, string draftId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import job {JobId} crashed")]
    private static partial void LogJobCrashed(ILogger logger, Exception ex, Guid jobId);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Guid id;
            try
            {
                id = await queue.DequeueAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await RunJobAsync(id, stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Runs a single job. Never throws; failures end up in the job's outcome.</summary>
    public async Task RunJobAsync(Guid id, CancellationToken ct)
    {
        var job = queue.MarkRunning(id);
        if (job is null)
        {
            return;
        }

        ImportOutcome outcome;
        try
        {
            using var scope = scopeFactory.CreateScope();
            var importer = scope.ServiceProvider.GetRequiredService<IRecipeImporter>();
            var progress = new JobProgress(queue, id);

            outcome = job.Kind switch
            {
                ImportJobKind.Reevaluate => await importer.ReevaluateAsync(progress, ct).ConfigureAwait(false),
                ImportJobKind.ExtractDraft or ImportJobKind.ExtractReceipt => await ExtractAsync(scope, importer, job.DraftId!, ct).ConfigureAwait(false),
                ImportJobKind.SaveDraft => await importer.SaveDraftAsync(
                    scope.ServiceProvider.GetRequiredService<DraftStore>().DraftFileOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.ReadMenu => await ReadMenuAsync(scope, importer, job.DraftId!, ct).ConfigureAwait(false),
                ImportJobKind.RateMenu => await importer.RateMenuAsync(
                    scope.ServiceProvider.GetRequiredService<DraftStore>().FolderOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.Product => await importer.ImportProductAsync(job.Barcode ?? string.Empty, ct).ConfigureAwait(false),
                ImportJobKind.Recipe => await importer.ImportAsync(job.Url ?? string.Empty, progress, ct).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"Unknown job kind {job.Kind}."),
            };
        }
#pragma warning disable CA1031 // A crashing job must not kill the worker loop.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogJobCrashed(logger, ex, id);
            outcome = ImportOutcome.Failed(new TextRef("Import.Error.Unexpected", ex.Message));
        }

        // Importing a recipe again that sits in the trash brings it back (ADR 0013).
        if (outcome.IsSuccess && job.Kind is ImportJobKind.Recipe or ImportJobKind.SaveDraft && outcome.RecipeId is { } recipeId)
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetService<Recipes.RecipeExtrasStore>()?.SetDeleted(recipeId, null);
            // A cookbook page keeps its book as household knowledge (ADR 0059).
            if (job.Kind == ImportJobKind.SaveDraft && scope.ServiceProvider.GetService<DraftStore>()?.Book(job.DraftId!) is { } book)
            {
                scope.ServiceProvider.GetService<Recipes.RecipeExtrasStore>()?.SetBook(recipeId, book);
            }
        }

        // A saved draft is no longer open on the import page.
        if (outcome.IsSuccess && job is { Kind: ImportJobKind.SaveDraft, DraftId: { } savedDraft })
        {
            MarkSaved(savedDraft);
        }

        queue.Complete(id, outcome);
        LogJobFinished(logger, id, job.Kind, outcome.IsSuccess ? ImportJobState.Succeeded : ImportJobState.Failed);
    }

    /// <summary>
    /// Writes the draft's "saved" marker. A vanished folder or a full volume is logged only:
    /// the recipe is stored already, and the job must still complete.
    /// </summary>
    private void MarkSaved(string draftId)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetService<DraftStore>()?.MarkSaved(draftId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogMarkFailed(logger, ex, draftId);
        }
    }

    /// <summary>Reads a draft, then drops the uploads: only the small draft JSON stays.</summary>
    private static async Task<ImportOutcome> ExtractAsync(
        IServiceScope scope, IRecipeImporter importer, string draftId, CancellationToken ct)
    {
        var drafts = scope.ServiceProvider.GetRequiredService<DraftStore>();
        var outcome = await importer.ExtractDraftAsync(drafts.FolderOf(draftId), ct).ConfigureAwait(false);
        drafts.DeleteInputs(draftId);
        return outcome;
    }

    /// <summary>Reads a menu photo, then drops the photo: only the dish list stays (ADR 0033).</summary>
    private static async Task<ImportOutcome> ReadMenuAsync(
        IServiceScope scope, IRecipeImporter importer, string draftId, CancellationToken ct)
    {
        var drafts = scope.ServiceProvider.GetRequiredService<DraftStore>();
        var outcome = await importer.ReadMenuAsync(drafts.FolderOf(draftId), ct).ConfigureAwait(false);
        drafts.DeleteInputs(draftId);
        return outcome;
    }

    /// <summary>Synchronous <see cref="IProgress{T}"/> that writes straight into the queue.</summary>
    private sealed class JobProgress(ImportJobScheduler queue, Guid id) : IProgress<ImportProgress>
    {
        public void Report(ImportProgress value) => queue.ReportProgress(id, value);
    }
}
