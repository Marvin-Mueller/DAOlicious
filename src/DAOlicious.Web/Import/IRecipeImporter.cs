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
    /// <param name="progress">Optional receiver for progress lines reported by the pipeline.</param>
    /// <param name="ct">Cancellation token; also respected as a timeout signal.</param>
    /// <returns>
    /// An <see cref="ImportOutcome"/> that is never null. Expected failures (invalid URL,
    /// process error, timeout) are represented as result values, not exceptions.
    /// </returns>
    Task<ImportOutcome> ImportAsync(string url, IProgress<ImportProgress>? progress, CancellationToken ct);

    /// <summary>
    /// Re-rates the stored recipes whose rating is older than the installed rules via
    /// <c>daolicious_ingest.rerate</c>: from the stored lines, no recipe is fetched again. Cheap
    /// when nothing changed (one query), so the app runs it after every start. On such a quiet
    /// start it also reads the number of portions of a few older web recipes within a short
    /// time budget (ADR 0019, addendum).
    /// </summary>
    Task<ImportOutcome> ReevaluateAsync(IProgress<ImportProgress>? progress, CancellationToken ct);

    /// <summary>
    /// Reads the inputs in a draft folder (photos, PDFs, text, social link) into
    /// <c>draft.json</c> via <c>daolicious_ingest.extract_draft</c> (Claude, ADR 0011).
    /// </summary>
    Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct);

    /// <summary>Rates and stores a checked draft via <c>daolicious_ingest.import_draft</c>.</summary>
    Task<ImportOutcome> SaveDraftAsync(string draftFile, CancellationToken ct);

    /// <summary>
    /// Fetches, rates and stores one product via <c>daolicious_ingest.product_import</c>
    /// (Open Food Facts, ADR 0032). <paramref name="barcode"/> is digits only.
    /// </summary>
    Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct);

    /// <summary>
    /// Writes, rates and stores the adapted version of one recipe for its substitutes via
    /// <c>daolicious_ingest.write_variant</c> (ADR 0034, wish 15c). <paramref name="swaps"/> is
    /// the stored key format (<c>1=Hafersahne|4=Reismehl</c>). Without an API key or with an
    /// answer that does not fit, nothing is stored and the outcome is a failure.
    /// </summary>
    Task<ImportOutcome> WriteVariantAsync(string recipeId, string swaps, CancellationToken ct) =>
        Task.FromResult(ImportOutcome.Failed(new TextRef("Recipe.Variant.Failed")));
}
