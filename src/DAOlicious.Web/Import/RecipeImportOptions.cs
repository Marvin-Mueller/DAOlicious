namespace DAOlicious.Web.Import;

/// <summary>
/// Configuration for the on-demand recipe import service.
///
/// Architecture note: the import service is a deliberate INGEST-event entry point.
/// It delegates all scraping, scoring, and DB writing to the Python pipeline
/// (daolicious_ingest.import_recipes). The Web project contains no scoring or
/// scraping logic itself — that remains exclusively in the Python ingest strand
/// (CLAUDE.md: "Ingest is expensive and offline. Runtime is cheap and read-only.").
///
/// Bound to configuration section "Daolicious:Ingest".
/// </summary>
public sealed class RecipeImportOptions
{
    /// <summary>
    /// Path to the Python interpreter.
    /// Default: <c>ingest/.venv/bin/python</c> relative to the repository root.
    /// Can be overridden to an absolute path in production.
    /// </summary>
    public string PythonPath { get; set; } = "ingest/.venv/bin/python";

    /// <summary>
    /// Working directory for the Python subprocess.
    /// Default: the repository root (resolved at startup relative to the assembly output dir).
    /// Leave empty to use the resolved repository root.
    /// </summary>
    public string WorkingDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Python module to invoke as <c>python -m &lt;Module&gt;</c>.
    /// Default: <c>daolicious_ingest.import_recipes</c>.
    /// </summary>
    public string Module { get; set; } = "daolicious_ingest.import_recipes";

    /// <summary>
    /// Path to the SQLite database file — forwarded as <c>--db</c> to the Python CLI.
    /// Mirrors <c>Daolicious:DbPath</c> and is resolved the same way.
    /// </summary>
    public string DbPath { get; set; } = "data/recipes.db";

    /// <summary>
    /// Maximum time in seconds to wait for a single-recipe import subprocess to complete.
    /// Default: 120 seconds (scraping, scoring and translating one recipe; the translation
    /// waits at most 45 s per request and never fails the import).
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Maximum time in seconds to wait for the re-rating batch subprocess to complete.
    /// Default: 600 seconds (batch may re-score and translate many recipes;
    /// role and translation requests stop at their own time budgets well before).
    /// The nightly search gets this time once per portal.
    /// </summary>
    public int RefreshTimeoutSeconds { get; set; } = 600;

    /// <summary>
    /// Re-rate outdated recipes in the background after the app started (after an
    /// update). Null = only in production, so tests and local runs stay quiet.
    /// </summary>
    public bool? ReevaluateOnStartup { get; set; }

    /// <summary>
    /// Seconds to wait after start, so the first minute of use (the request that woke the
    /// machine and the pages opened right after it) does not share the CPU with the job.
    /// </summary>
    public int ReevaluateDelaySeconds { get; set; } = 60;

    /// <summary>
    /// Look for new recipes once a night (<see cref="DiscoverNightly"/>, ADR 0094). Off unless the
    /// installation asks for it (fly.toml): nobody's server should visit a portal unasked.
    /// </summary>
    public bool DiscoverRecipes { get; set; }

    /// <summary>
    /// Names of the portals the search reads only on request (<see cref="Import.PrivatePortals"/>):
    /// their terms leave only private use open, or there are none. For an installation that only
    /// people known to its operator use.
    /// </summary>
    public IReadOnlyList<string> PrivatePortals { get; set; } = [];

    /// <summary>
    /// Timeout for reading or drafting a recipe with Claude (up to 90 s per request, a dish draft may need two,
    /// plus shrinking images and the oEmbed call).
    /// </summary>
    public int ExtractTimeoutSeconds { get; set; } = 200;

    /// <summary>
    /// Timeout for reading a menu photo: up to 20k output tokens in one request of at most
    /// 300 s (<c>menu_photo.MENU_REQUEST_TIMEOUT_S</c>), one retry, plus shrinking images.
    /// </summary>
    public int MenuReadTimeoutSeconds { get; set; } = 660;

    /// <summary>
    /// Timeout for one product (Open Food Facts call of at most 10 s, one retry, plus rating).
    /// </summary>
    public int ProductTimeoutSeconds { get; set; } = 45;
}
