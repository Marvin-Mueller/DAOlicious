using DAOlicious.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DAOlicious.Web.Health;

/// <summary>
/// Schema check of <c>recipes.db</c> (<c>docs/data-contract.md</c>): a file stamped with a
/// newer schema than this app knows was written by a newer ingest, typically after a
/// rollback of the image. The app still reads it through its column checks, so this is
/// <see cref="HealthStatus.Degraded"/> (<c>/healthz</c> stays 200, Fly does not restart),
/// which the 6-hourly ops check reports. One <c>PRAGMA</c>, read-only.
/// </summary>
public sealed class SchemaHealthCheck(string dbPath) : IHealthCheck
{
    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(Judge(RecipeDbSchema.ReadVersion(dbPath), RecipeDbSchema.KnownVersion));

    /// <summary>
    /// The rule: unknown (missing or unreadable file, reported by the "database" check) and
    /// versions up to <paramref name="app"/> are fine; a newer file is degraded.
    /// </summary>
    /// <param name="db">Version stamped in the file, null when it cannot be read.</param>
    /// <param name="app">Newest version this app reads.</param>
    public static HealthCheckResult Judge(int? db, int app) => db switch
    {
        null => HealthCheckResult.Healthy("schema unknown"),
        { } v when v > app => HealthCheckResult.Degraded(
            $"Recipe DB schema {v} is newer than this app reads ({app}); new fields are ignored until the app is updated."),
        { } v => HealthCheckResult.Healthy($"schema {v}"),
    };
}
