using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>What an import job does.</summary>
public enum ImportJobKind
{
    /// <summary>Import (or re-import) a single recipe URL.</summary>
    Recipe = 0,

    // 1 was "re-import every recipe" (button removed, docs/product/rejected.md).

    /// <summary>Read a photo, PDF, text or social post into a draft (Claude, ADR 0011).</summary>
    ExtractDraft = 2,

    /// <summary>Rate and store a draft the person has checked.</summary>
    SaveDraft = 3,

    /// <summary>
    /// Bring stored ratings up to date after an update: re-rates only rows rated with
    /// older rules, from their stored lines (no fetching). Started by the app itself.
    /// </summary>
    Reevaluate = 4,

    /// <summary>Fetch, rate and store one product from Open Food Facts (ADR 0032).</summary>
    Product = 5,

    /// <summary>Read a menu photo into a menu draft (Claude, ADR 0033).</summary>
    ReadMenu = 6,

    /// <summary>Rate the dishes of a menu draft the household has checked.</summary>
    RateMenu = 7,

    /// <summary>Read a receipt photo or PDF into receipt text (ADR 0030 point 4).</summary>
    ExtractReceipt = 8,

    /// <summary>Match a plate photo against the household's own recipes (Claude, docs/features/plate-photo.md).</summary>
    MatchPlate = 9,

    /// <summary>
    /// Write the adapted version of one recipe for a set of substitutes once (LLM at ingest,
    /// ADR 0034): <c>daolicious_ingest.write_variant</c>.
    /// </summary>
    Variant = 10,

    /// <summary>Read a product label photo into an ingredient list to check.</summary>
    ExtractLabel = 11,

    /// <summary>Rate and store the checked list of a label photo as the product of its barcode.</summary>
    SaveLabel = 12,

    /// <summary>
    /// Set or remove a homemade link of the household and rebuild its overlay (ADR 0073):
    /// <c>daolicious_ingest.homemade link</c> or <c>unlink</c>; without an ingredient only the
    /// rebuild after a recipe was saved (<c>refresh</c>).
    /// </summary>
    Homemade = 13,

    /// <summary>Pick a print design for a description (Claude, docs/features/menu-booklet.md).</summary>
    DesignMenu = 14,

    /// <summary>The nightly search for new recipes on the allowed portals (ADR 0094). Started by the app itself.</summary>
    Discover = 15,

    /// <summary>Say what a scanned photo shows and hand it to its reader (Claude, ADR 0095).</summary>
    Recognise = 16,

    /// <summary>Rate an ingredient list a host typed, without storing a recipe (docs/features/host-guide.md).</summary>
    HostList = 17,

    /// <summary>Lay out the household's cookbook for a book printer (ADR 0100): <c>daolicious_ingest.book_pdf</c>.</summary>
    CookbookPdf = 18,

    /// <summary>Read a photographed shopping list into lines to check (Claude, ADR 0095).</summary>
    ExtractList = 19,

    /// <summary>Read an allergy pass or words about a person (Claude, docs/features/person-in-own-words.md).</summary>
    ReadPerson = 20,

    /// <summary>Name the foods in the photos of a walk along fridge and cupboards (Claude, ADR 0098).</summary>
    TakeStock = 21,

    /// <summary>
    /// Translate what was stored without its translations, after whoever added it has the recipe.
    /// Gives way to anything somebody waits for. Started by the app itself.
    /// </summary>
    Translate = 22,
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
    string? DraftId = null,
    string? Barcode = null,
    string? HouseholdId = null,
    string? VariantOf = null,
    string? Swaps = null,
    string? VariantBase = null,
    bool InBackground = false,
    string? PushTo = null,
    string? PushOrigin = null,
    bool Seen = false,
    string? Ingredient = null,
    string? HomemadeRecipe = null,
    DateOnly? Day = null,
    ImportSketch? Sketch = null,
    bool Unchecked = false)
{
    /// <summary>
    /// Started to run on while the person does something else
    /// (<see cref="IImportJobScheduler.RunInBackground"/>): a push says when it has ended.
    /// </summary>
    public bool IsBackgroundImport => InBackground && Kind is ImportJobKind.Recipe or ImportJobKind.ExtractDraft or ImportJobKind.SaveDraft;

    /// <summary>
    /// Where the finished import leads: the recipe, with a way to take it back when it was
    /// stored without a person checking it (<see cref="Unchecked"/>).
    /// </summary>
    public string? RecipeHref => RecipeId is { } recipe ? $"/recipe/{recipe}{(Unchecked ? $"?{AddedParam}=1" : null)}" : null;

    /// <summary>Query parameter of a recipe page that offers to take the recipe back.</summary>
    public const string AddedParam = "added";

    /// <summary>
    /// Stable recipe ID derived from <see cref="Url"/> (for example
    /// <c>chefkoch-123</c>), or null for jobs without a URL.
    /// </summary>
    public string? RecipeId => Outcome?.RecipeId ?? VariantOf ?? HomemadeRecipe ?? WebRecipeId.RecipeIdFor(Url);

    /// <summary>Whether the job imports for this household (ADR 0036; no household = household one).</summary>
    public bool IsFor(string householdId) =>
        string.Equals(HouseholdId ?? Household.HouseholdRegistry.HomeId, householdId, StringComparison.Ordinal);

    /// <summary>A recipe is being added: its status page shows it taking shape.</summary>
    public bool AddsRecipe => Kind is ImportJobKind.Recipe or ImportJobKind.ExtractDraft or ImportJobKind.SaveDraft;

    /// <summary>True once the job has succeeded or failed.</summary>
    public bool IsFinished => State is ImportJobState.Succeeded or ImportJobState.Failed;

    /// <summary>Text naming a job of this kind in lists and on the status page; null = named by its URL or barcode.</summary>
    public static TextRef? TitleOf(ImportJobKind kind) => kind switch
    {
        ImportJobKind.Reevaluate => new TextRef("Import.ReevaluateJob"),
        ImportJobKind.ExtractDraft => new TextRef("Draft.Job.Read"),
        ImportJobKind.SaveDraft => new TextRef("Draft.Job.Save"),
        ImportJobKind.ReadMenu => new TextRef("Menu.Job.Read"),
        ImportJobKind.RateMenu => new TextRef("Menu.Job.Rate"),
        ImportJobKind.ExtractReceipt => new TextRef("Receipt.File.Reading"),
        ImportJobKind.MatchPlate => new TextRef("Diary.Plate.Reading"),
        ImportJobKind.Variant => new TextRef("Recipe.Variant.Job"),
        ImportJobKind.ExtractLabel => new TextRef("Scan.Label.Reading"),
        ImportJobKind.SaveLabel => new TextRef("Scan.Label.Saving"),
        ImportJobKind.Homemade => new TextRef("Homemade.Job"),
        ImportJobKind.DesignMenu => new TextRef("Booklet.Design.Own.Working"),
        ImportJobKind.Recognise => new TextRef("Recognise.Working"),
        ImportJobKind.ExtractList => new TextRef("Recognise.Reading"),
        ImportJobKind.TakeStock => new TextRef("Stock.Working"),
        ImportJobKind.CookbookPdf => new TextRef("Cookbook.Order.Working"),
        ImportJobKind.ReadPerson => new TextRef("People.Words.Reading"),
        ImportJobKind.Recipe or ImportJobKind.Product or ImportJobKind.Discover or ImportJobKind.HostList or ImportJobKind.Translate => null,
        _ => null,
    };
}
