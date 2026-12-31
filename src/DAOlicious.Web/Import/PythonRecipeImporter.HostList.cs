using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>Rating a host's list (docs/features/host-guide.md).</summary>
public sealed partial class PythonRecipeImporter
{
    /// <inheritdoc />
    public async Task<ImportOutcome> RateHostListAsync(string draftFolder, CancellationToken ct)
    {
        var (pythonPath, workingDir, _) = ResolvePaths(_options);
        return await RunPipelineAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.host_list", "--dir", draftFolder],
            timeoutSeconds: Math.Max(_options.TimeoutSeconds, _options.ExtractTimeoutSeconds),
            successFallback: new TextRef("Menu.Rated"),
            progress: null,
            ct).ConfigureAwait(false);
    }
}
