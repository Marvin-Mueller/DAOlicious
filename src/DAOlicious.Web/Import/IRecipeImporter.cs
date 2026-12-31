using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>
/// On-demand recipe import service.
///
/// Implementations must delegate all scraping, scoring, and persistence to the
/// Python ingest pipeline. The Web project itself contains no scraping or scoring
/// logic — this interface is the only ingest entry-point from the runtime path.
/// </summary>
public interface IRecipeImporter
{
    /// <summary>
    /// Imports a single Chefkoch recipe URL by invoking the Python pipeline as a subprocess.
    /// </summary>
    /// <param name="url">The Chefkoch recipe URL to import.</param>
    /// <param name="householdId">The household the recipe joins (ADR 0036); null = household one.</param>
    /// <param name="progress">Optional receiver for progress lines reported by the pipeline.</param>
    /// <param name="ct">Cancellation token; also respected as a timeout signal.</param>
    /// <returns>
    /// An <see cref="ImportOutcome"/> that is never null. Expected failures (invalid URL,
    /// process error, timeout) are represented as result values, not exceptions.
    /// </returns>
    Task<ImportOutcome> ImportAsync(string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct);

    /// <summary>
    /// Re-rates the stored recipes whose rating is older than the installed rules via
    /// <c>daolicious_ingest.rerate</c>: from the stored lines, no recipe is fetched again. Cheap
    /// when nothing changed (one query), so the app runs it after every start. On such a quiet
    /// start it also reads the number of portions of a few older web recipes within a short
    /// time budget (ADR 0019, addendum).
    /// </summary>
    Task<ImportOutcome> ReevaluateAsync(IProgress<ImportProgress>? progress, CancellationToken ct);

    /// <summary>
    /// Reads and rates a few new recipes of the allowed portals via <c>daolicious_ingest.discover</c>
    /// (ADR 0094). A day that is done already ends after one query.
    /// </summary>
    Task<ImportOutcome> DiscoverAsync(DateOnly day, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Import.Failed")));

    /// <summary>
    /// Lays out the cookbook in <paramref name="folder"/> for a book printer via <c>daolicious_ingest.book_pdf</c>
    /// (ADR 0100): <c>sheets.json</c> becomes <c>book.pdf</c> and <c>pages.json</c>.
    /// </summary>
    Task<ImportOutcome> LayOutCookbookAsync(string folder, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Cookbook.Order.Failed")));

    /// <summary>
    /// Reads the inputs in a draft folder (photos, PDFs, text, social link) into
    /// <c>draft.json</c> via <c>daolicious_ingest.extract_draft</c> (Claude, ADR 0011).
    /// </summary>
    Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct);

    /// <summary>
    /// Rates and stores a checked draft via <c>daolicious_ingest.import_draft</c> for
    /// <paramref name="householdId"/> (null = household one).
    /// </summary>
    Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct);

    /// <summary>The same, telling <paramref name="progress"/> what the recipe holds before it is rated.</summary>
    Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) =>
        SaveDraftAsync(draftFile, householdId, ct);

    /// <summary>
    /// Fetches, rates and stores one product via <c>daolicious_ingest.product_import</c>
    /// (Open Food Facts, ADR 0032). <paramref name="barcode"/> is digits only.
    /// </summary>
    Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct);

    /// <summary>
    /// Rates and stores the checked list of a label photo (<paramref name="labelFile"/>, the
    /// folder's <c>label.json</c>) as the product of <paramref name="barcode"/> for
    /// <paramref name="householdId"/> only, via <c>daolicious_ingest.product_import --label</c>.
    /// </summary>
    Task<ImportOutcome> SaveProductLabelAsync(string barcode, string labelFile, string? householdId, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Scan.Label.Failed")));

    /// <summary>
    /// Reads the menu photos in a draft folder into <c>menu.json</c> via
    /// <c>daolicious_ingest.menu_photo</c> (Claude, ADR 0033).
    /// </summary>
    Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct);

    /// <summary>
    /// Rates the checked <c>menu.json</c> of a draft folder into <c>dishes.json</c> via
    /// <c>daolicious_ingest.menu_photo --rate</c> (flags per dish, likely hidden ingredients).
    /// </summary>
    Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct);

    /// <summary>
    /// Rates what a host has put into a draft folder (list, photos, link or whole recipe) into
    /// <c>rated.json</c> via <c>daolicious_ingest.host_list</c>. Stores no recipe; only a plain list
    /// never goes to a paid service.
    /// </summary>
    Task<ImportOutcome> RateHostListAsync(string draftFolder, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Import.Failed")));

    /// <summary>
    /// Writes, rates and stores the adapted version of one recipe for its substitutes via
    /// <c>daolicious_ingest.write_variant</c> (ADR 0034). <paramref name="swaps"/> is
    /// the stored key format (<c>1=Hafersahne|4=Reismehl</c>). Without an API key or with an
    /// answer that does not fit, nothing is stored and the outcome is a failure.
    /// <paramref name="onBase"/> null writes on the original, <c>own:&lt;household&gt;</c> on that
    /// household's own version.
    /// </summary>
    Task<ImportOutcome> WriteVariantAsync(string recipeId, string swaps, string? onBase, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Recipe.Variant.Failed")));

    /// <summary>
    /// Makes the translations stored recipes still miss (<c>daolicious_ingest.translate_recipes</c>).
    /// Can be stopped anywhere; the next run goes on.
    /// </summary>
    Task<ImportOutcome> TranslateAsync(CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Import.Failed")));

    /// <summary>
    /// Sets the household's homemade link for <paramref name="ingredient"/> to
    /// <paramref name="recipeId"/>, or removes it when null, and rebuilds the household's overlay (ADR 0073).
    /// Without an ingredient the links stay and only the overlay is brought up to date.
    /// </summary>
    Task<ImportOutcome> HomemadeAsync(string? householdId, string? ingredient, string? recipeId, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Homemade.Failed")));
}
