namespace DAOlicious.Web.Operations;

/// <summary>Where the app keeps its data (all on the Fly volume in production) and which version runs.</summary>
/// <param name="DbPath">Recipe DB.</param>
/// <param name="ProfilesPath">People (profiles.json).</param>
/// <param name="GroupsPath">Saved groups (groups.json).</param>
/// <param name="ImagesPath">Downloaded recipe images.</param>
/// <param name="Version">Deployed version (commit), "dev" locally.</param>
/// <param name="StartedAt">When this process started.</param>
public sealed record OpsPaths(
    string DbPath, string ProfilesPath, string GroupsPath, string ImagesPath, string Version, DateTimeOffset StartedAt)
{
    /// <summary>Folder of the recipe DB (the data volume).</summary>
    public string DataDir => Path.GetDirectoryName(Path.GetFullPath(DbPath))!;

    /// <summary>LLM cache of the ingest (saves API costs on re-imports), if present.</summary>
    public string LlmCachePath => Path.Combine(DataDir, "llm-role-cache.sqlite");

    /// <summary>Error journal on the data volume.</summary>
    public string ErrorJournalPath => Path.Combine(DataDir, "ops", "errors.jsonl");

    /// <summary>Monthly use counts per route (<see cref="UsageCounters"/>).</summary>
    public string UsageCountsPath => Path.Combine(DataDir, "ops", "usage.json");

    /// <summary>Browser measures of the last days (<see cref="WebVitals"/>).</summary>
    public string WebVitalsPath => Path.Combine(DataDir, "ops", "vitals.json");

    /// <summary>Lowest available memory per hour (<see cref="MemoryWatch"/>).</summary>
    public string MemoryPath => Path.Combine(DataDir, "ops", "memory.json");

    /// <summary>Last calls of the scheduled check and the backup (<see cref="OutsideChecks"/>).</summary>
    public string OutsideChecksPath => Path.Combine(DataDir, "ops", "outside-checks.json");

    /// <summary>Restarts of a hanging app, written by <c>deploy/watchdog.sh</c>.</summary>
    public string RestartsPath => Path.Combine(DataDir, "ops", "restarts.log");
}
