using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>The nightly search for new recipes (ADR 0094).</summary>
public sealed partial class PythonRecipeImporter
{
    /// <inheritdoc />
    public Task<ImportOutcome> DiscoverAsync(DateOnly day, CancellationToken ct)
    {
        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        return RunPipelineAsync(
            pythonPath, workingDir, BuildDiscoverArgumentList(dbPath, day),
            _options.RefreshTimeoutSeconds, new TextRef("Import.RefreshDone"), progress: null, ct, background: true);
    }

    /// <summary>Argument list for the nightly search: <c>-m daolicious_ingest.discover --db dbPath --day 2026-12-24</c>.</summary>
    internal static IReadOnlyList<string> BuildDiscoverArgumentList(string dbPath, DateOnly day) =>
        ["-m", "daolicious_ingest.discover", "--db", dbPath, "--day", day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)];
}
