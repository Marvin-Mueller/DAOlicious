namespace DAOlicious.Web.Import;

/// <summary>The command lines of the ingest, testable without starting a process.</summary>
public sealed partial class PythonRecipeImporter
{
    /// <summary>Nobody waits for the other languages: they are a job of their own.</summary>
    private const string TranslateLater = "--translate-later";

    /// <summary>
    /// Builds the argument list for a single-recipe import subprocess.
    /// Returns the list in the order: <c>-m, module, url, --db, dbPath</c>.
    /// Internal for testability — call without starting a real process.
    /// </summary>
    internal static IReadOnlyList<string> BuildArgumentList(
        string module, string url, string dbPath, string? householdId = null) =>
        ["-m", module, url, "--db", dbPath, TranslateLater, .. HouseholdArgs(householdId)];

    /// <summary>
    /// <c>--household id</c> for a household other than household one (the pipeline's default),
    /// only for a well-formed id (ADR 0036).
    /// </summary>
    internal static IReadOnlyList<string> HouseholdArgs(string? householdId) =>
        Household.HouseholdIndex.IsId(householdId) ? ["--household", householdId!] : [];

    /// <summary>Argument list for re-rating outdated rows: <c>-m daolicious_ingest.rerate --db dbPath</c>.</summary>
    internal static IReadOnlyList<string> BuildReevaluateArgumentList(string dbPath) =>
        ["-m", "daolicious_ingest.rerate", "--db", dbPath];
}
