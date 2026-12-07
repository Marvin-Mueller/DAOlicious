namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The full SIGHI list lives in the private repo DAOlicious-data (ADR 0016). Cloud sessions
/// and the deploy have it; public CI and forks only have the demo excerpt. Tests that check
/// histamine values against the full list run only when it is present.
/// </summary>
internal static class TestSighi
{
    private static readonly string RepoRoot =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    /// <summary>True when <c>data/sighi-cache.json</c> (full list) is present.</summary>
    public static bool HasFullList { get; } = File.Exists(Path.Combine(RepoRoot, "data", "sighi-cache.json"));

    /// <summary>Full list when present, else the demo excerpt.</summary>
    public static SighiProfileRepository Load() => HasFullList
        ? SighiProfileRepository.LoadFromDefaultPaths()
        : SighiProfileRepository.LoadFromFiles(
            Path.Combine(RepoRoot, "data", "sighi-demo.json"),
            Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "lactose.json"));
}
