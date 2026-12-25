using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>The nightly search for new recipes (ADR 0094).</summary>
public sealed partial class PythonRecipeImporter
{
    private readonly HouseholdOnlyPortals? _householdOnly;

    /// <inheritdoc />
    public Task<ImportOutcome> DiscoverAsync(DateOnly day, CancellationToken ct)
    {
        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        var also = _householdOnly?.Readable ?? [];
        // One limit for all, longer with every portal: a slow one should leave time for those after it.
        return RunPipelineAsync(
            pythonPath, workingDir, BuildDiscoverArgumentList(dbPath, day, also),
            _options.RefreshTimeoutSeconds * (1 + also.Count), new TextRef("Import.RefreshDone"), progress: null, ct, background: true);
    }

    /// <summary>Argument list for the nightly search: <c>-m daolicious_ingest.discover --db dbPath --day 2026-12-24 --also Migusto</c>.</summary>
    internal static IReadOnlyList<string> BuildDiscoverArgumentList(string dbPath, DateOnly day, IReadOnlyList<string> also) =>
        ["-m", "daolicious_ingest.discover", "--db", dbPath, "--day", day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), .. also.SelectMany(name => new[] { "--also", name })];
}
