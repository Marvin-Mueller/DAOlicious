using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Web.Tests;

/// <summary>
/// End-to-end tests for <c>/healthz</c>: reachable without the site password,
/// healthy only when the recipe DB can be read.
/// </summary>
public sealed class HealthEndpointTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-health-" + Guid.NewGuid().ToString("N"));

    public HealthEndpointTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private string DbPath => Path.Combine(_dir, "recipes.db");

    private void CreateDb()
    {
        using var conn = new SqliteConnection($"Data Source={DbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "CREATE TABLE recipes (id TEXT PRIMARY KEY); INSERT INTO recipes VALUES ('a');";
        _ = cmd.ExecuteNonQuery();
    }

    /// <summary>A schema version far beyond the one this app knows.</summary>
    private const int FutureSchema = 99;

    private void StampFutureSchema()
    {
        using var conn = new SqliteConnection($"Data Source={DbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA user_version = 99";
        _ = cmd.ExecuteNonQuery();
    }

    private async Task<(HttpStatusCode Status, string Body)> GetHealthAsync()
    {
        await using var factory = new HealthTestFactory(DbPath);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/healthz", UriKind.Relative));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReadableDatabaseIsHealthyWithoutCredentials()
    {
        CreateDb();
        var (status, body) = await GetHealthAsync();
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task MissingDatabaseIsUnhealthy()
    {
        var (status, body) = await GetHealthAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal("Unhealthy", body);
    }

    [Fact]
    public async Task DatabaseNewerThanTheAppIsDegradedButStillAnswers200()
    {
        CreateDb();
        Assert.True(FutureSchema > Data.RecipeDbSchema.KnownVersion);
        StampFutureSchema();

        var (status, body) = await GetHealthAsync();
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Degraded", body);
    }

    private sealed class HealthTestFactory(string dbPath) : WebApplicationFactory<Program>
    {
        /// <summary>
        /// UseSetting instead of ConfigureAppConfiguration: Program.cs reads the
        /// DB path before Build(), when only host settings are visible.
        /// </summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", dbPath)
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("Daolicious:Api:Token", "test-secret");
    }
}
