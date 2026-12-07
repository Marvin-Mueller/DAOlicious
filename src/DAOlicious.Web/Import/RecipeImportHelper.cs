using System.Text.RegularExpressions;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Pure, stateless helpers for recipe import — no I/O, no process starts.
/// Extracted from <see cref="PythonRecipeImporter"/> so tests can verify
/// URL validation and argument construction without spinning up a subprocess.
/// </summary>
public static partial class RecipeImportHelper
{
    // Matches the Python CLI summary line:
    //   Summary: N refreshed, M skipped, K failed.
    [GeneratedRegex(
        @"Summary:\s*(\d+)\s*refreshed,\s*(\d+)\s*skipped,\s*(\d+)\s*failed\.",
        RegexOptions.CultureInvariant)]
    private static partial Regex SummaryLineRegex();

    // Matches the Python CLI progress line (flushed before each recipe):
    //   Progress: 3/12 https://www.chefkoch.de/rezepte/...
    [GeneratedRegex(@"^Progress:\s*([0-9]+)/([0-9]+)\s*(\S*)", RegexOptions.CultureInvariant)]
    private static partial Regex ProgressLineRegex();

    // Mirrors Python's re.search(r"/rezepte/(\d+)/", url) in import_recipes.py.
    // re.search means the pattern can appear anywhere in the string (not anchored),
    // and the digit segment must be followed by a literal slash.
    // [0-9]+ is used instead of \d+ to restrict to ASCII digits — .NET's \d
    // matches all Unicode decimal digits by default, which would allow IDs like
    // "٤٤٣" that Chefkoch never produces.  Explicit [0-9] ensures byte-for-byte
    // parity with real Chefkoch URLs and avoids unexpected DB keys.
    [GeneratedRegex(@"/rezepte/([0-9]+)/", RegexOptions.CultureInvariant)]
    private static partial Regex RecipeIdSegmentRegex();

    // Python result line of a written recipe: "  OK      <id>  verdict=<name>  <url>"
    [GeneratedRegex(@"^\s*OK\s+([A-Za-z0-9_-]+)\s+verdict=", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex OkLineRegex();

    // Python reason line of a failed import: "Error-Code: <code>"
    [GeneratedRegex(@"^Error-Code:\s*([a-z_]+)\s*$", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex ErrorCodeLineRegex();

    /// <summary>
    /// Returns the ID of the recipe the pipeline wrote (first <c>OK</c> line), or null.
    /// Needed for sites other than Chefkoch, whose IDs are hashes of the URL.
    /// </summary>
    public static string? ParseImportedRecipeId(string? stdout) =>
        string.IsNullOrEmpty(stdout) || OkLineRegex().Match(stdout) is not { Success: true } m
            ? null
            : m.Groups[1].Value;

    /// <summary>
    /// Turns the pipeline's <c>Error-Code:</c> line into a message that says what to do,
    /// or null when there is none or the reason is unknown.
    /// </summary>
    public static TextRef? ParseErrorCode(string? stdout) =>
        string.IsNullOrEmpty(stdout) || ErrorCodeLineRegex().Match(stdout) is not { Success: true } m
            ? null
            : m.Groups[1].Value switch
            {
                // Codes of import_recipes.error_code in the Python ingest.
                "robots" => new TextRef("Import.Error.Robots"),
                "no_recipe" => new TextRef("Import.Error.NoRecipe"),
                "invalid_url" => new TextRef("Import.Error.BadLink"),
                "unreachable" => new TextRef("Import.Error.Unreachable"),
                // Codes of extract_draft / import_draft (photo, PDF, text, posts).
                "no_caption" => new TextRef("Draft.Error.NoCaption"),
                "not_recipe" => new TextRef("Draft.Error.NotRecipe"),
                "llm_off" => new TextRef("Draft.Error.Off"),
                "llm_failed" => new TextRef("Draft.Error.Failed"),
                "too_large" => new TextRef("Draft.Error.TooLarge"),
                "unsupported_file" => new TextRef("Draft.Error.FileType"),
                "invalid_draft" => new TextRef("Draft.Error.Invalid"),
                _ => null,
            };

    /// <summary>
    /// Validates a recipe link from any website (web UI and share target).
    /// </summary>
    public static TextRef? ValidateRecipeAddress(string? recipeAddress) =>
        PythonRecipeImporter.ValidateRecipeUrl(recipeAddress);

    /// <summary>
    /// Extracts a stable, idempotent recipe ID from a Chefkoch URL.
    ///
    /// Schema: <c>chefkoch-&lt;numeric-recipe-id&gt;</c>
    ///
    /// The numeric ID is the digit sequence in the path segment after
    /// <c>/rezepte/</c>.  Example:
    /// <code>
    ///   https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html
    ///   → "chefkoch-4432551781096876"
    /// </code>
    ///
    /// This mirrors Python's <c>recipe_id_from_url</c> in
    /// <c>daolicious_ingest/import_recipes.py</c>, which uses
    /// <c>re.search(r"/rezepte/(\d+)/", url)</c>.  Key difference:
    /// Python raises a <c>ValueError</c> on no match; this method
    /// returns <see langword="null"/> so callers can null-check without
    /// try/catch.
    /// </summary>
    /// <param name="address">
    /// Chefkoch URL.  Does not need to pass <see cref="ValidateChefkochAddress"/>
    /// first — the ID is extracted from any URL that contains a
    /// <c>/rezepte/&lt;digits&gt;/</c> segment.
    /// </param>
    /// <returns>
    /// A stable identifier of the form <c>chefkoch-&lt;digits&gt;</c>, or
    /// <see langword="null"/> when <paramref name="address"/> is
    /// <see langword="null"/>, empty, whitespace, or contains no
    /// <c>/rezepte/&lt;digits&gt;/</c> segment.
    /// </returns>
    public static string? RecipeIdFromAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var match = RecipeIdSegmentRegex().Match(address);
        return match.Success ? $"chefkoch-{match.Groups[1].Value}" : null;
    }

    /// <summary>
    /// Validates <paramref name="recipeAddress"/> against the Chefkoch recipe URL pattern.
    ///
    /// Accepted form: <c>https://www.chefkoch.de/rezepte/&lt;digits&gt;/...</c>
    ///
    /// This mirrors Python's <c>validate_chefkoch_url</c> (defense-in-depth):
    /// the check is repeated here so the Web layer can return a fast, friendly
    /// error before ever spawning a subprocess.
    /// </summary>
    /// <returns>
    /// <see langword="null"/> when the address is valid;
    /// a human-readable error string otherwise.
    /// </returns>
    public static TextRef? ValidateChefkochAddress(string recipeAddress) =>
        PythonRecipeImporter.ValidateUrl(recipeAddress);

    /// <summary>
    /// Builds the <c>ArgumentList</c> entries for a single-recipe import subprocess.
    ///
    /// Order: <c>-m</c>, <paramref name="module"/>,
    ///        <paramref name="url"/>, <c>--db</c>, <paramref name="dbPath"/>.
    ///
    /// Each entry is a discrete argument — no shell interpolation occurs.
    /// </summary>
    public static IReadOnlyList<string> BuildImportArgumentList(
        string module, string url, string dbPath) =>
        PythonRecipeImporter.BuildArgumentList(module, url, dbPath);

    /// <summary>
    /// Builds the <c>ArgumentList</c> entries for the refresh-all batch subprocess.
    ///
    /// Order: <c>-m</c>, <paramref name="module"/>,
    ///        <c>--refresh-all</c>, <c>--db</c>, <paramref name="dbPath"/>.
    ///
    /// No URL argument — the pipeline reads all stored recipes from the DB itself.
    /// Each entry is a discrete argument — no shell interpolation occurs.
    /// </summary>
    public static IReadOnlyList<string> BuildRefreshAllArgumentList(
        string module, string dbPath) =>
        PythonRecipeImporter.BuildRefreshAllArgumentList(module, dbPath);

    /// <summary>
    /// Parses a Python CLI stdout block for the structured summary line and
    /// returns a localized display text for the web UI.
    ///
    /// Expected input format (last line of <c>_print_results</c> output):
    /// <c>Summary: N refreshed, M skipped, K failed.</c>
    ///
    /// Output examples:
    /// <list type="bullet">
    ///   <item><c>"3 re-rated, 0 skipped."</c> — zero failures (success banner)</item>
    ///   <item><c>"2 re-rated, 1 skipped, 1 errors."</c> — with failures (error banner)</item>
    /// </list>
    /// </summary>
    /// <param name="stdout">Full stdout from the Python subprocess, or just the summary line.</param>
    /// <returns>
    /// A display text, or <see langword="null"/> when no summary line is found.
    /// </returns>
    public static TextRef? ParseRefreshSummary(string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        var match = SummaryLineRegex().Match(stdout);
        if (!match.Success)
        {
            return null;
        }

        var refreshed = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var skipped = int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        var failed = int.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);

        return failed == 0
            ? new TextRef("Import.Summary", refreshed, skipped)
            : new TextRef("Import.SummaryWithErrors", refreshed, skipped, failed);
    }

    /// <summary>
    /// Parses a single stdout line of the form <c>Progress: 3/12 &lt;url&gt;</c>.
    /// </summary>
    /// <returns>The parsed progress, or <see langword="null"/> for any other line.</returns>
    public static ImportProgress? ParseProgressLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        var match = ProgressLineRegex().Match(line);
        if (!match.Success
            || !int.TryParse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var current)
            || !int.TryParse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture, out var total)
            || total <= 0)
        {
            return null;
        }

        var url = match.Groups[3].Value;
        return new ImportProgress(current, total, url.Length == 0 ? null : url);
    }
}
