using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DAOlicious.Web.Health;

/// <summary>
/// Liveness/readiness for the hosted instance (<c>/healthz</c>): the recipe DB
/// exists and can be read. Read-only and cheap, so it fits the runtime path.
/// Used by the Fly.io service check and the post-deploy smoke test.
/// </summary>
public sealed class DatabaseHealthCheck(string dbPath) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(dbPath))
        {
            return HealthCheckResult.Unhealthy("Recipe DB missing.");
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadOnly,
        }.ToString();

        var conn = new SqliteConnection(connectionString);
        await using (conn.ConfigureAwait(false))
        {
            try
            {
                await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
                var cmd = conn.CreateCommand();
                await using (cmd.ConfigureAwait(false))
                {
                    cmd.CommandText = "SELECT COUNT(*) FROM recipes";
                    var count = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                    return HealthCheckResult.Healthy($"{count} recipes");
                }
            }
            catch (SqliteException ex)
            {
                return HealthCheckResult.Unhealthy("Recipe DB not readable.", ex);
            }
        }
    }
}
