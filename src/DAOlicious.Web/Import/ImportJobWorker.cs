using DAOlicious.Web.History;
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not note recipe {RecipeId} in the history")]
    private static partial void LogNoteFailed(ILogger logger, Exception ex, string recipeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push for import job {JobId} failed")]
    private static partial void LogPushFailed(ILogger logger, Exception ex, Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import job {JobId} ({Kind}) stopped: the machine was short of memory")]
    private static partial void LogStoppedForMemory(ILogger logger, Guid jobId, ImportJobKind kind);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import job {JobId} crashed")]
    private static partial void LogJobCrashed(ILogger logger, Exception ex, Guid jobId);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var id = await queue.DequeueAsync(stoppingToken).ConfigureAwait(false);
                using var turn = await queue.TakeTurnAsync(stoppingToken).ConfigureAwait(false);
                await RunJobAsync(id, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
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

        // A household deleted after the job was queued: its job adds nothing any more,
        // neither to the deleted id nor, by falling back, to household one.
        if (job.HouseholdId is { } owner && IsDeleted(owner))
        {
            queue.Complete(id, ImportOutcome.Failed(new TextRef("Import.Error.Unexpected", "household deleted")));
            LogJobFinished(logger, id, job.Kind, ImportJobState.Failed);
            return;
        }

        var known = job.Kind is ImportJobKind.Recipe or ImportJobKind.SaveDraft ? RecipesOf(job) : null;
        ModelAccess.SetFor(job.HouseholdId);
        ImportOutcome outcome;
        try
        {
            using var scope = scopeFactory.CreateScope();
            var importer = scope.ServiceProvider.GetRequiredService<IRecipeImporter>();
            var progress = new JobProgress(queue, id);

            outcome = job.Kind switch
            {
                ImportJobKind.Reevaluate => await importer.ReevaluateAsync(progress, ct).ConfigureAwait(false),
                ImportJobKind.Translate => await TranslateAsync(importer, ct).ConfigureAwait(false),
                ImportJobKind.Discover when job.Day is { } day => await queue.RunGivingWayAsync(stop => importer.DiscoverAsync(day, stop), ct).ConfigureAwait(false),
                ImportJobKind.ExtractDraft => await ReadRecipeAsync(scope, importer, job, progress, ct).ConfigureAwait(false),
                ImportJobKind.ExtractReceipt or ImportJobKind.MatchPlate or ImportJobKind.ExtractLabel or ImportJobKind.ExtractList or ImportJobKind.ReadPerson => await ExtractAsync(DraftsOf(scope, job), importer, job.DraftId!, ct).ConfigureAwait(false),
                ImportJobKind.Recognise => await RecogniseAsync(DraftsOf(scope, job), importer, job, ct).ConfigureAwait(false),
                ImportJobKind.TakeStock when !DraftsOf(scope, job).IsStock(job.DraftId) => Superseded,
                ImportJobKind.TakeStock => await importer.ExtractDraftAsync(DraftsOf(scope, job).FolderOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.DesignMenu => await DesignMenuAsync(scope, importer, job, ct).ConfigureAwait(false),
                ImportJobKind.CookbookPdf => await importer.LayOutCookbookAsync(DraftsOf(scope, job).FolderOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.SaveDraft => await importer.SaveDraftAsync(
                    DraftsOf(scope, job).DraftFileOf(job.DraftId!), job.HouseholdId, progress, ct).ConfigureAwait(false),
                ImportJobKind.ReadMenu => await ReadMenuAsync(DraftsOf(scope, job), importer, job.DraftId!, ct).ConfigureAwait(false),
                ImportJobKind.RateMenu => await importer.RateMenuAsync(
                    DraftsOf(scope, job).FolderOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.HostList => await importer.RateHostListAsync(
                    DraftsOf(scope, job).FolderOf(job.DraftId!), ct).ConfigureAwait(false),
                ImportJobKind.Product => await importer.ImportProductAsync(job.Barcode ?? string.Empty, ct).ConfigureAwait(false),
                ImportJobKind.SaveLabel => await SaveLabelAsync(DraftsOf(scope, job), importer, job, ct).ConfigureAwait(false),
                ImportJobKind.Variant => await importer.WriteVariantAsync(job.VariantOf ?? string.Empty, job.Swaps ?? string.Empty, job.VariantBase, ct).ConfigureAwait(false),
                ImportJobKind.Homemade => await importer.HomemadeAsync(job.HouseholdId, job.Ingredient, job.HomemadeRecipe, ct).ConfigureAwait(false),
                ImportJobKind.Recipe => await importer.ImportAsync(job.Url ?? string.Empty, job.HouseholdId, progress, ct).ConfigureAwait(false),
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

        // A recipe read with certainty was stored by the same job, as if its draft had been saved.
        job = queue.Find(id) ?? job;
        if (outcome.StoppedForMemory)
        {
            LogStoppedForMemory(logger, id, job.Kind);
        }

        // Importing a recipe again that sits in the trash brings it back (ADR 0013).
        if (outcome.IsSuccess && job.Kind is ImportJobKind.Recipe or ImportJobKind.SaveDraft && outcome.RecipeId is { } recipeId)
        {
            // The importing household's extras, not the app's (a job runs outside any request).
            using var scope = scopeFactory.CreateScope();
            var extras = job.HouseholdId is null
                ? scope.ServiceProvider.GetService<Recipes.RecipeExtrasStore>()
                : scope.ServiceProvider.GetService<Household.HouseholdRegistry>()?.Find(job.HouseholdId)?.Extras;
            var returned = extras?.Get(recipeId).DeletedAt is not null;
            extras?.SetDeleted(recipeId, null);
            if (known is not null && (returned || !known.ContainsKey(recipeId)))
            {
                NoteInHistory(job, recipeId);
            }

            // A cookbook page keeps its book as household knowledge (docs/features/cookbook-pages.md), in the
            // household that saved the draft.
            if (job is { Kind: ImportJobKind.SaveDraft, DraftId: { } draftId } && DraftsOf(scope, job).Book(draftId) is { } book)
            {
                extras?.SetBook(recipeId, book);
            }

            // A second save of the same draft (two quick taps) must not count its version twice.
            if (job is { Kind: ImportJobKind.SaveDraft, DraftId: { } version }
                && DraftsOf(scope, job) is var versions && !versions.IsSaved(version) && versions.Comeback(version) is { } comeback)
            {
                if (comeback.Continues is { } dish)
                {
                    extras?.SetComeback(recipeId, dish);
                }
                else
                {
                    extras?.SaveComeback(recipeId, comeback.Dish, comeback.RecipeId is null ? null : comeback.Replaces);
                }
            }
        }

        // A saved draft is no longer open on the import page.
        if (outcome.IsSuccess && job is { Kind: ImportJobKind.SaveDraft, DraftId: { } savedDraft })
        {
            MarkSaved(job, savedDraft, outcome.RecipeId);
        }

        // Before the save counts as done, so the recipe opened next already says it is being rated.
        if (outcome.IsSuccess && job.Kind is ImportJobKind.Recipe or ImportJobKind.SaveDraft && HasHomemadeLinks(job))
        {
            _ = queue.EnqueueHomemadeRefresh(job.HouseholdId);
        }

        queue.Complete(id, outcome);
        if (outcome.Untranslated)
        {
            _ = queue.EnqueueTranslate();
        }

        LogJobFinished(logger, id, job.Kind, outcome.IsSuccess ? ImportJobState.Succeeded : ImportJobState.Failed);
        // Not awaited: a slow push service must not hold up the next import in the queue.
        var finished = queue.Find(id) ?? job;
        _ = Task.Run(() => TellDeviceAsync(finished, outcome, ct), CancellationToken.None);
    }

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

    /// <summary>A background import tells the device that started it (<see cref="ImportDonePush"/>); never throws.</summary>
    private async Task TellDeviceAsync(ImportJob job, ImportOutcome outcome, CancellationToken ct)
    {
        if (!job.IsBackgroundImport || job.PushTo is null)
        {
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var title = job is { Kind: ImportJobKind.ExtractDraft, DraftId: { } draftId } && outcome.IsSuccess
                ? DraftsOf(scope, job).Read(draftId)?.Title
                : null;
            await ImportDonePush.SendAsync(scope.ServiceProvider, job, outcome, title, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A push that fails must not touch the finished job.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogPushFailed(logger, ex, job.Id);
        }
    }

    /// <summary>
    /// Writes the draft's "saved" marker. A vanished folder or a full volume is logged only:
    /// the recipe is stored already, and the job must still complete.
    /// </summary>
    private void MarkSaved(ImportJob job, string draftId, string? recipe)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            DraftsOf(scope, job).MarkSaved(draftId, recipe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogMarkFailed(logger, ex, draftId);
        }
    }

    /// <summary>Reads a recipe and, when the reading is certain (<c>draft_trust.py</c>), stores it right away.</summary>
    private async Task<ImportOutcome> ReadRecipeAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, JobProgress progress, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        var outcome = await ExtractAsync(drafts, importer, id, ct).ConfigureAwait(false);
        if (!outcome.IsSuccess || drafts.Read(id) is not { Sure: true } draft || !IsNew(scope, job, draft))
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

    /// <summary>Reads a draft, then drops the uploads: only the small draft JSON stays.</summary>
    private static async Task<ImportOutcome> ExtractAsync(
        DraftStore drafts, IRecipeImporter importer, string draftId, CancellationToken ct)
    {
        if (DropSuperseded(drafts, draftId))
        {
            return Superseded;
        }

        var outcome = await importer.ExtractDraftAsync(drafts.FolderOf(draftId), ct).ConfigureAwait(false);
        DropRead(drafts, draftId);
        return outcome;
    }

    /// <summary>
    /// Recognises a scanned photo and, when that is certain, hands it on to its reader. The photo stays,
    /// so the person can have it read as something else (ADR 0095).
    /// </summary>
    private async Task<ImportOutcome> RecogniseAsync(DraftStore drafts, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var id = job.DraftId!;
        var outcome = await importer.ExtractDraftAsync(drafts.FolderOf(id), ct).ConfigureAwait(false);
        if (outcome.IsSuccess && drafts.ScanOf(id) is { Sure: true } found)
        {
            // A further page of what was scanned before it: that is read again, with all its pages.
            var scan = drafts.JoinPages(id, found.Kind) ?? id;
            var before = drafts.ScanTargetOf(scan);
            _ = await ScanHandover.StartAsync(
                drafts, scan, found.Kind, (kind, draft) => queue.Find(queue.RunInBackground(queue.EnqueueReader(kind, draft, job.HouseholdId)))!, ct).ConfigureAwait(false);
            // The reading without the new page; one that is still running is dropped when it is done.
            if (before is not null && queue.Find(before.JobId) is not { IsFinished: false })
            {
                _ = queue.TryDiscard(drafts, before.DraftId);
            }
        }

        return outcome;
    }

    /// <summary>Keeps the picked print design for the household that described it, then drops the folder with the words.</summary>
    private static async Task<ImportOutcome> DesignMenuAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        try
        {
            var outcome = await importer.ExtractDraftAsync(drafts.FolderOf(id), ct).ConfigureAwait(false);
            var designs = job.HouseholdId is { } household
                ? scope.ServiceProvider.GetRequiredService<Household.HouseholdRegistry>().Find(household)?.MenuDesigns
                : scope.ServiceProvider.GetRequiredService<Planning.MenuDesignStore>();
            return !outcome.IsSuccess || (drafts.DesignOf(id) is { } design && designs?.Add(design) == true)
                ? outcome
                : ImportOutcome.Failed(new TextRef("Booklet.Design.Own.Failed"));
        }
        finally
        {
            drafts.Delete(id);
        }
    }

    /// <summary>Stores the checked list of a label photo for the household, then drops the folder: the label row holds it now.</summary>
    private static async Task<ImportOutcome> SaveLabelAsync(
        DraftStore drafts, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var outcome = await importer.SaveProductLabelAsync(
            job.Barcode ?? string.Empty, drafts.LabelFileOf(job.DraftId!), job.HouseholdId, ct).ConfigureAwait(false);
        if (outcome.IsSuccess)
        {
            drafts.DeleteLabel(job.DraftId);
        }

        return outcome;
    }

    /// <summary>
    /// The drafts of the household that started the job (ADR 0036); a job runs
    /// outside any request, where the plain store would be household one's.
    /// </summary>
    private static DraftStore DraftsOf(IServiceScope scope, ImportJob job)
    {
        if (job.HouseholdId is not { } id)
        {
            return scope.ServiceProvider.GetRequiredService<DraftStore>();
        }

        // Never household one's drafts for another household's job, also not after a delete.
        return scope.ServiceProvider.GetService<Household.HouseholdRegistry>()?.Find(id)?.Drafts
            ?? throw new InvalidOperationException("The job's household no longer exists.");
    }

    /// <summary>
    /// Whether the job's household makes an ingredient itself (ADR 0073): then what it saved changes
    /// other ratings. Those are a job of their own, because a stock used in every soup would eat into
    /// the save's time limit. An unreadable DB answers no; the next start catches up.
    /// </summary>
    private bool HasHomemadeLinks(ImportJob job)
    {
        using var scope = scopeFactory.CreateScope();
        var shared = scope.ServiceProvider.GetService<Household.SharedRecipes>();
        return shared is not null && new Recipes.FailSafeRecipeQuery(
            shared.For(job.HouseholdId ?? Household.HouseholdRegistry.HomeId).Query, logger).HomemadeLinks().Count > 0;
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

    /// <summary>The job's household was deleted; without households (tests) nothing is.</summary>
    private bool IsDeleted(string householdId)
    {
        using var scope = scopeFactory.CreateScope();
        return scope.ServiceProvider.GetService<Household.HouseholdRegistry>() is { } registry && registry.Find(householdId) is null;
    }
    /// <summary>Reads a menu photo, then drops the photo: only the dish list stays (ADR 0033).</summary>
    private static async Task<ImportOutcome> ReadMenuAsync(
        DraftStore drafts, IRecipeImporter importer, string draftId, CancellationToken ct)
    {
        if (DropSuperseded(drafts, draftId))
        {
            return Superseded;
        }

        var outcome = await importer.ReadMenuAsync(drafts.FolderOf(draftId), ct).ConfigureAwait(false);
        DropRead(drafts, draftId);
        return outcome;
    }

    /// <summary>Drops the uploads of a read draft, or all of it when its photo is read as something else by now (ADR 0095).</summary>
    private static void DropRead(DraftStore drafts, string draftId)
    {
        if (!DropSuperseded(drafts, draftId))
        {
            drafts.DeleteInputs(draftId);
        }
    }

    /// <summary>What a draft ends with whose photo went to another reading while it waited: nobody sees it.</summary>
    private static ImportOutcome Superseded => ImportOutcome.Failed(new TextRef("Recognise.Failed"));

    /// <summary>Deletes a draft whose photo is read again by now; before the reading it also saves the request.</summary>
    private static bool DropSuperseded(DraftStore drafts, string draftId)
    {
        var superseded = drafts.IsSuperseded(draftId);
        if (superseded)
        {
            drafts.Delete(draftId);
        }

        return superseded;
    }

    /// <summary>Synchronous <see cref="IProgress{T}"/> that writes straight into the queue.</summary>
    private sealed class JobProgress(ImportJobScheduler queue, Guid id) : IProgress<ImportProgress>
    {
        public void Report(ImportProgress value) => queue.ReportProgress(id, value);
    }
}
