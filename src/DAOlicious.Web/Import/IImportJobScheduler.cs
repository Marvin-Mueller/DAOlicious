namespace DAOlicious.Web.Import;

/// <summary>
/// In-process job queue for recipe imports. Pages and the Verdict API enqueue work
/// here and return immediately; <see cref="ImportJobWorker"/> runs the jobs one
/// after another in the background.
///
/// Running jobs strictly one at a time keeps SQLite writes serialised and the
/// small hosted machine responsive. Jobs live in memory only: a restart forgets
/// them, which is acceptable because an import can simply be started again.
/// </summary>
public interface IImportJobScheduler
{
    /// <summary>
    /// Queues an import of <paramref name="url"/>. If a job for the same URL is
    /// already queued or running, that job is returned instead of a new one.
    /// </summary>
    ImportJob EnqueueRecipe(string url);

    /// <summary>
    /// Queues re-rating the recipes whose rating is older than the installed rules
    /// (after an update). Returns the queued or running one if there is one.
    /// </summary>
    ImportJob EnqueueReevaluate();

    /// <summary>Queues the nightly search for new recipes for <paramref name="day"/> (<see cref="DiscoverNightly"/>).</summary>
    ImportJob EnqueueDiscover(DateOnly day);

    /// <summary>Queues reading a draft folder (photo, PDF, text, post) with Claude.</summary>
    ImportJob EnqueueExtractDraft(string draftId);

    /// <summary>Queues reading a receipt folder (<see cref="DraftStore.CreateReceiptAsync"/>).</summary>
    ImportJob EnqueueExtractReceipt(string draftId);

    /// <summary>Queues matching a plate photo folder (<see cref="DraftStore.CreatePlateAsync"/>).</summary>
    ImportJob EnqueueMatchPlate(string draftId);

    /// <summary>Queues reading an allergy pass or words about a person (<see cref="DraftStore.CreatePersonAsync"/>).</summary>
    ImportJob EnqueueReadPerson(string draftId);

    /// <summary>Queues picking a print design for a description (<see cref="DraftStore.CreateDesign"/>).</summary>
    ImportJob EnqueueDesignMenu(string draftId);

    /// <summary>Queues rating the list a host typed (<see cref="DraftStore.CreateHostListAsync"/>).</summary>
    ImportJob EnqueueHostList(string draftId);

    /// <summary>Queues recognising what the photo of a scan folder shows (ADR 0095).</summary>
    ImportJob EnqueueRecognise(string draftId);

    /// <summary>Queues reading a photographed shopping list (<see cref="DraftStore.ListLinesOf"/>).</summary>
    ImportJob EnqueueExtractList(string draftId);

    /// <summary>Queues naming the foods in the photos of a walk that are not read yet (ADR 0098).</summary>
    ImportJob EnqueueTakeStock(string draftId);

    /// <summary>Queues laying out the cookbook of a folder (<see cref="DraftStore.CreateCookbook"/>).</summary>
    ImportJob EnqueueCookbookPdf(string draftId);

    /// <summary>Queues rating and storing a checked draft.</summary>
    ImportJob EnqueueSaveDraft(string draftId);

    /// <summary>
    /// Queues fetching one product by its normalised barcode (scan sheet). At most one job per
    /// barcode is queued or running; that one is returned.
    /// </summary>
    ImportJob EnqueueProduct(string barcode);

    /// <summary>Queues reading a label photo folder (<see cref="DraftStore.CreateLabelAsync"/>).</summary>
    ImportJob EnqueueExtractLabel(string draftId);

    /// <summary>Queues rating and storing the checked list of a label folder for its barcode.</summary>
    ImportJob EnqueueSaveLabel(string draftId, string barcode);

    /// <summary>Queues reading a menu photo draft.</summary>
    ImportJob EnqueueReadMenu(string draftId);

    /// <summary>Queues rating the dishes of a checked menu draft.</summary>
    ImportJob EnqueueRateMenu(string draftId);

    /// <summary>
    /// Queues writing the adapted version of a recipe for its substitutes (<paramref name="swaps"/>
    /// in the stored key format, <c>1=Hafersahne|4=Reismehl</c>). At most one job per recipe and
    /// swaps is queued or running; that one is returned. <paramref name="onBase"/> names the text
    /// the swaps belong to: null or <c>original</c>, or a household's own version
    /// (<c>own:&lt;household&gt;</c>).
    /// </summary>
    ImportJob EnqueueVariant(string recipeId, string swaps, string? onBase = null);

    /// <summary>
    /// Queues setting the household's homemade link for <paramref name="ingredient"/> to
    /// <paramref name="recipeId"/>, or removing it when <paramref name="recipeId"/> is null
    /// (ADR 0073). At most one job per ingredient and recipe is queued or running; that one is returned.
    /// </summary>
    ImportJob EnqueueHomemade(string ingredient, string? recipeId);

    /// <summary>
    /// Queues rating what the requesting household's homemade links change, after the text of one of
    /// its recipes did (ADR 0073). A refresh still waiting is returned; one already running is not,
    /// because it may have read the text from before.
    /// </summary>
    ImportJob EnqueueHomemadeRefresh();

    /// <summary>
    /// Marks an import as running in the background: the person may stay on its status page or go
    /// on, then the round button shows it until it is done and seen, and this device gets
    /// a push when it ends (if it has reminders on). Returns the job's id for chaining.
    /// </summary>
    Guid RunInBackground(ImportJob job);

    /// <summary>
    /// Keeps what a look at <paramref name="url"/> showed, for the import that may follow: the
    /// person sees the recipe they just chose from the first moment.
    /// </summary>
    void Foresee(string url, ImportSketch sketch);

    /// <summary>Adds what is known of the recipe a job is adding.</summary>
    void Sketch(Guid id, ImportSketch sketch);

    /// <summary>The person looked at the finished job (its status page or draft): the round button lets it go.</summary>
    void MarkSeen(Guid id);

    /// <summary>Returns the current snapshot of a job, or null if it is unknown or expired.</summary>
    ImportJob? Find(Guid id);

    /// <summary>
    /// Number of jobs that will run before <paramref name="id"/> (including a
    /// running one). Zero when the job is running, finished or unknown.
    /// </summary>
    int JobsAhead(Guid id);

    /// <summary>Most recently enqueued jobs, newest first.</summary>
    IReadOnlyList<ImportJob> Recent(int count);

    /// <summary>
    /// Waits until the job has finished and returns its final snapshot.
    /// Cancelling <paramref name="ct"/> stops the wait, not the job.
    /// </summary>
    Task<ImportJob> WaitForCompletionAsync(Guid id, CancellationToken ct);
}
