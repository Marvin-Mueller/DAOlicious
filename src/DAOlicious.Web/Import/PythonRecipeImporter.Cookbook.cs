using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>The cookbook for a book printer (ADR 0099).</summary>
public sealed partial class PythonRecipeImporter
{
    /// <inheritdoc />
    public Task<ImportOutcome> LayOutCookbookAsync(string folder, CancellationToken ct)
    {
        var (pythonPath, workingDir, _) = ResolvePaths(_options);
        return RunPipelineAsync(
            pythonPath, workingDir, ["-m", "daolicious_ingest.book_pdf", "--dir", folder],
            _options.RefreshTimeoutSeconds, new TextRef("Cookbook.Order"), progress: null, ct, background: true);
    }
}
