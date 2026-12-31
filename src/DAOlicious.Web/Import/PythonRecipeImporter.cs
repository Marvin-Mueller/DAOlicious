using System.Diagnostics;
using System.Text.RegularExpressions;
using DAOlicious.Web.Localization;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// Implements <see cref="IRecipeImporter"/> by launching the Python ingest pipeline
/// as a subprocess.
///
/// Architecture decision: all scraping, scoring, and DB writing stays in the Python
/// ingest strand. This class is only an on-demand trigger — it validates the URL,
/// builds the argument list, and delegates the actual work to
/// <c>python -m daolicious_ingest.import_recipes &lt;url&gt; --db &lt;dbPath&gt;</c>.
/// No scraping or scoring logic exists in this class (CLAUDE.md invariant).
///
/// Security: <c>UseShellExecute = false</c> and <c>ArgumentList</c> (not a shell
/// string) ensure the URL cannot be used for shell injection.
/// </summary>
public sealed partial class PythonRecipeImporter : IRecipeImporter
{
    // Chefkoch recipe URLs (browser extension API): https://www.chefkoch.de/rezepte/<digits>/...
    // The Regex is compiled once via the source-generated partial method.
    [GeneratedRegex(@"^https://www\.chefkoch\.de/rezepte/\d+/", RegexOptions.CultureInvariant)]
    private static partial Regex ChefkochRecipeUrlRegex();

    private readonly RecipeImportOptions _options;
    private readonly WarmReader _reader;

    /// <summary>Initialises the importer with the bound options and the reader that is up already.</summary>
    public PythonRecipeImporter(IOptions<RecipeImportOptions> options, WarmReader reader, HouseholdOnlyPortals? householdOnly = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _reader = reader;
        _options = options.Value;
        _householdOnly = householdOnly;
    }

    /// <inheritdoc />
    public async Task<ImportOutcome> ImportAsync(
        string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);

        // Hard URL validation (defense-in-depth, before starting any process).
        var validationError = ValidateRecipeUrl(url);
        if (validationError is not null)
        {
            return ImportOutcome.Invalid(validationError);
        }

        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        var argList = BuildArgumentList(_options.Module, url, dbPath, householdId);

        return await RunAloneAsync(
            pythonPath,
            workingDir,
            argList,
            timeoutSeconds: _options.TimeoutSeconds,
            successFallback: new TextRef("Import.Done"),
            progress,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ImportOutcome> ReevaluateAsync(
        IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        return await RunAloneAsync(
            pythonPath,
            workingDir,
            BuildReevaluateArgumentList(dbPath),
            timeoutSeconds: _options.RefreshTimeoutSeconds,
            successFallback: new TextRef("Import.RefreshDone"),
            progress,
            ct,
            background: true).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct)
    {
        var done = new TextRef("Draft.Ready");
        if (await _reader.RunAsync(WarmReader.Draft, draftFolder, _options.ExtractTimeoutSeconds, done, ct).ConfigureAwait(false) is { } read)
        {
            return read;
        }

        var (pythonPath, workingDir, _) = ResolvePaths(_options);
        return await RunAloneAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.extract_draft", "--dir", draftFolder],
            timeoutSeconds: _options.ExtractTimeoutSeconds,
            successFallback: done,
            progress: null,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct)
    {
        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        return await RunAloneAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.import_draft", draftFile, "--db", dbPath, .. HouseholdArgs(householdId)],
            timeoutSeconds: _options.TimeoutSeconds,
            successFallback: new TextRef("Import.Done"),
            progress: null,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) =>
        RunProductAsync(barcode, [], ct);

    /// <inheritdoc />
    public Task<ImportOutcome> SaveProductLabelAsync(string barcode, string labelFile, string? householdId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(labelFile);
        return RunProductAsync(barcode, ["--label", labelFile, .. HouseholdArgs(householdId)], ct);
    }

    /// <summary><c>daolicious_ingest.product_import</c> for one barcode, with a lookup or a checked label.</summary>
    private async Task<ImportOutcome> RunProductAsync(string barcode, string[] source, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(barcode);
        // Defense in depth: only digits reach the argument list (the endpoint checked the check digit).
        if (barcode.Length is < 8 or > 14 || !barcode.All(char.IsAsciiDigit))
        {
            return ImportOutcome.Invalid(new TextRef("Scan.Invalid"));
        }

        var (pythonPath, workingDir, dbPath) = ResolvePaths(_options);
        return await RunAloneAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.product_import", barcode, .. source, "--db", dbPath],
            timeoutSeconds: _options.ProductTimeoutSeconds,
            successFallback: new TextRef("Scan.Found"),
            progress: null,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct)
    {
        var done = new TextRef("Menu.Ready");
        return await _reader.RunAsync(WarmReader.Menu, draftFolder, _options.MenuReadTimeoutSeconds, done, ct).ConfigureAwait(false)
            ?? await RunMenuAsync(["--dir", draftFolder], _options.MenuReadTimeoutSeconds, done, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) =>
        RunMenuAsync(["--dir", draftFolder, "--rate"], _options.TimeoutSeconds, new TextRef("Menu.Rated"), ct);

    private async Task<ImportOutcome> RunMenuAsync(string[] arguments, int timeoutSeconds, TextRef done, CancellationToken ct)
    {
        var (pythonPath, workingDir, _) = ResolvePaths(_options);
        return await RunAloneAsync(
            pythonPath,
            workingDir,
            ["-m", "daolicious_ingest.menu_photo", .. arguments],
            timeoutSeconds,
            successFallback: done,
            progress: null,
            ct).ConfigureAwait(false);
    }

    // ------------------------------------------------------------------
    // Testable helpers (internal so the test project can access them)
    // ------------------------------------------------------------------

    /// <summary>
    /// Validates a recipe URL from any website: absolute http(s) with a host name.
    /// Returns null on success, or an error message on failure. The Python side
    /// (<c>scrape_web.validate_recipe_url</c>) repeats this and also blocks private
    /// addresses; this check gives a fast, friendly answer before starting a process.
    /// </summary>
    internal static TextRef? ValidateRecipeUrl(string? url) => url switch
    {
        null or "" => new TextRef("Import.Error.Empty"),
        _ when string.IsNullOrWhiteSpace(url) => new TextRef("Import.Error.Empty"),
        _ when !IsWebLink(url) => new TextRef("Import.Error.NotLink"),
        _ => null,
    };

    private static bool IsWebLink(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.Host.Contains('.', StringComparison.Ordinal)
        && string.IsNullOrEmpty(uri.UserInfo);

    /// <summary>
    /// Validates the URL against the Chefkoch recipe pattern (browser extension API).
    /// Returns null on success, or an error message string on failure.
    /// </summary>
    internal static TextRef? ValidateUrl(string url) =>
        FirstError(
            string.IsNullOrWhiteSpace(url)
                ? new TextRef("Import.Error.Empty")
                : null,
            !url.StartsWith("https://", StringComparison.Ordinal)
                ? new TextRef("Import.Error.Https")
                : null,
            !url.StartsWith("https://www.chefkoch.de/", StringComparison.Ordinal)
                ? new TextRef("Import.Error.Host")
                : null,
            !ChefkochRecipeUrlRegex().IsMatch(url)
                ? new TextRef("Import.Error.NotRecipe")
                : null);

    /// <summary>Returns the first non-null value from <paramref name="errors"/>, or null.</summary>
    private static TextRef? FirstError(params TextRef?[] errors) =>
        Array.Find(errors, static e => e is not null);

    /// <summary>
    /// Builds the argument list for a single-recipe import subprocess.
    /// Returns the list in the order: <c>-m, module, url, --db, dbPath</c>.
    /// Internal for testability — call without starting a real process.
    /// </summary>
    internal static IReadOnlyList<string> BuildArgumentList(
        string module, string url, string dbPath, string? householdId = null) =>
        ["-m", module, url, "--db", dbPath, .. HouseholdArgs(householdId)];

    /// <summary>
    /// <c>--household id</c> for a household other than household one (the pipeline's default),
    /// only for a well-formed id (ADR 0036).
    /// </summary>
    internal static IReadOnlyList<string> HouseholdArgs(string? householdId) =>
        Household.HouseholdIndex.IsId(householdId) ? ["--household", householdId!] : [];

    /// <summary>Argument list for re-rating outdated rows: <c>-m daolicious_ingest.rerate --db dbPath</c>.</summary>
    internal static IReadOnlyList<string> BuildReevaluateArgumentList(string dbPath) =>
        ["-m", "daolicious_ingest.rerate", "--db", dbPath];

    // ------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Resolves python path, working directory, and DB path from options.
    /// Relative paths are resolved relative to the repository root (5 levels up
    /// from the assembly output directory — same strategy as SighiProfileRepository).
    /// </summary>
    internal static (string pythonPath, string workingDir, string dbPath) ResolvePaths(
        RecipeImportOptions opts)
    {
        var assemblyDir = Path.GetDirectoryName(
            System.Reflection.Assembly.GetExecutingAssembly().Location)!;

        // Assembly output: src/DAOlicious.Web/bin/{Config}/net11.0/
        // → 5 levels up reaches the repository root.
        var repoRoot = Path.GetFullPath(
            Path.Combine(assemblyDir, "..", "..", "..", "..", ".."));

        var workingDir = ResolveRelativeOrAbsolute(opts.WorkingDirectory, repoRoot, repoRoot);
        var pythonPath = ResolveRelativeOrAbsolute(opts.PythonPath, repoRoot);
        var dbPath = ResolveRelativeOrAbsolute(opts.DbPath, repoRoot);

        return (pythonPath, workingDir, dbPath);
    }

    /// <summary>
    /// Resolves a path that may be relative (to <paramref name="baseDir"/>) or absolute.
    /// When <paramref name="path"/> is null or whitespace, <paramref name="fallback"/> is returned.
    /// </summary>
    private static string ResolveRelativeOrAbsolute(
        string? path, string baseDir, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return fallback ?? baseDir;
        }

#pragma warning disable IDE0046 // Intentional: avoiding nested ternary (RCS1238 conflict)
        if (Path.IsPathRooted(path))
        {
            return path;
        }
#pragma warning restore IDE0046

        return Path.GetFullPath(Path.Combine(baseDir, path));
    }
}
