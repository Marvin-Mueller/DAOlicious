using DAOlicious.Web.Household;

namespace DAOlicious.Web.Import;

/// <summary>
/// Whether the running job's ingest process gets the Claude key. Jobs of the agent's demo
/// household never do (ADR 0038): automated checks cost nothing. Flows with the job's async calls,
/// so no importer method has to pass it on.
/// </summary>
internal static class ModelAccess
{
    /// <summary>Environment variable with the Claude key (docs/configuration.md).</summary>
    public const string KeyName = "ANTHROPIC_API_KEY";

    private static readonly AsyncLocal<bool> Off = new();

    /// <summary>True inside a job that must not call the model.</summary>
    public static bool IsOff => Off.Value;

    /// <summary>Sets the access for the job of <paramref name="householdId"/>, until the calling async method returns.</summary>
    public static void SetFor(string? householdId) => Off.Value = householdId == HouseholdRegistry.DemoId;
}
