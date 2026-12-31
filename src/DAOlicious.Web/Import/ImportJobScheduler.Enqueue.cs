namespace DAOlicious.Web.Import;

/// <summary>One method per kind of job: what it needs, and into the queue.</summary>
public sealed partial class ImportJobScheduler
{
    /// <inheritdoc />
    public ImportJob EnqueueRecipe(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return Enqueue(ImportJobKind.Recipe, url.Trim());
    }

    /// <inheritdoc />
    public ImportJob EnqueueReevaluate() => Enqueue(ImportJobKind.Reevaluate, url: null);

    /// <inheritdoc />
    public ImportJob EnqueueDiscover(DateOnly day) =>
        EnqueueFor(householdId: null, ImportJobKind.Discover, url: null, day: day);

    /// <inheritdoc />
    public ImportJob EnqueueExtractDraft(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractDraft, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueExtractReceipt(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractReceipt, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueMatchPlate(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.MatchPlate, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueDesignMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.DesignMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueHostList(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.HostList, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueReadPerson(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ReadPerson, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueRecognise(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.Recognise, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueExtractList(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractList, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueTakeStock(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.TakeStock, url: null, draftId);
    }

    /// <summary>
    /// Queues the reader of a recognised photo for <paramref name="householdId"/>. The worker's call: a job
    /// runs outside any request, so it names the household.
    /// </summary>
    public ImportJob EnqueueReader(ImportJobKind kind, string draftId, string? householdId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return EnqueueFor(householdId, kind, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueCookbookPdf(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.CookbookPdf, url: null, draftId);
    }

    /// <summary>
    /// The running job read a draft nobody has to check: the same job goes on and stores it, so
    /// whoever waits for it, on its page or by its ring, waits for the recipe.
    /// </summary>
    public void GoOnSaving(Guid id, ImportSketch sketch)
    {
        ArgumentNullException.ThrowIfNull(sketch);
        _ = Update(id, j => j with { Kind = ImportJobKind.SaveDraft, Unchecked = true, Sketch = j.Sketch?.With(sketch) ?? sketch });
    }

    /// <inheritdoc />
    public ImportJob EnqueueSaveDraft(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.SaveDraft, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueProduct(string barcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        return Enqueue(ImportJobKind.Product, url: null, barcode: barcode);
    }

    /// <inheritdoc />
    public ImportJob EnqueueExtractLabel(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractLabel, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueSaveLabel(string draftId, string barcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        return Enqueue(ImportJobKind.SaveLabel, url: null, draftId, barcode);
    }

    /// <inheritdoc />
    public ImportJob EnqueueReadMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ReadMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueRateMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.RateMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueVariant(string recipeId, string swaps, string? onBase = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(swaps);
        var variantBase = onBase is null or DAOlicious.Data.StoredVariant.OriginalBase ? null : onBase;
        return Enqueue(ImportJobKind.Variant, url: null, variantOf: recipeId, swaps: swaps, variantBase: variantBase);
    }

    /// <inheritdoc />
    public ImportJob EnqueueHomemade(string ingredient, string? recipeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ingredient);
        return Enqueue(ImportJobKind.Homemade, url: null, ingredient: ingredient, homemadeRecipe: recipeId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueHomemadeRefresh() => EnqueueHomemadeRefresh(_household());

    /// <summary>
    /// Queues rating what <paramref name="householdId"/>'s homemade links change after it saved or
    /// imported a recipe. The worker's call: a job runs outside any request, so it names the household.
    /// </summary>
    public ImportJob EnqueueHomemadeRefresh(string? householdId) =>
        EnqueueFor(householdId, ImportJobKind.Homemade, url: null);

    /// <summary>Queues translating what was stored without translations. A running one may have missed the newest recipe.</summary>
    public ImportJob EnqueueTranslate() => EnqueueFor(householdId: null, ImportJobKind.Translate, url: null);
}
