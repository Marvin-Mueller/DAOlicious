using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary><see cref="KnowledgeCoverage"/>: the ingest's coverage row, or null when there is none.</summary>
public sealed class KnowledgeCoverageTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), "dao-coverage-" + Guid.NewGuid().ToString("N") + ".db");

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }

    [Fact]
    public void MissingFileIsNull() => Assert.Null(KnowledgeCoverage.Read(_db));

    [Fact]
    public void MissingTableOrRowIsNull()
    {
        Execute("CREATE TABLE recipes (id TEXT PRIMARY KEY);");
        Assert.Null(KnowledgeCoverage.Read(_db));

        Execute("CREATE TABLE ingest_meta (key TEXT PRIMARY KEY, value TEXT);");
        Assert.Null(KnowledgeCoverage.Read(_db));
    }

    [Fact]
    public void BrokenJsonIsNull()
    {
        Execute("CREATE TABLE ingest_meta (key TEXT PRIMARY KEY, value TEXT); INSERT INTO ingest_meta VALUES ('knowledge_coverage', '{');");
        Assert.Null(KnowledgeCoverage.Read(_db));
    }

    [Fact]
    public void StoredRowIsReadAsJson()
    {
        Execute("""
            CREATE TABLE ingest_meta (key TEXT PRIMARY KEY, value TEXT);
            INSERT INTO ingest_meta VALUES ('knowledge_coverage', '{"recipes":4,"gap_lines":{"unknown":2}}');
            """);

        var coverage = Assert.NotNull(KnowledgeCoverage.Read(_db));

        Assert.Equal(4, coverage.GetProperty("recipes").GetInt32());
        Assert.Equal(2, coverage.GetProperty("gap_lines").GetProperty("unknown").GetInt32());
    }

    private void Execute(string sql)
    {
        using var conn = new SqliteConnection($"Data Source={_db}");
        conn.Open();
        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed test SQL
        cmd.CommandText = sql;
#pragma warning restore CA2100
        _ = cmd.ExecuteNonQuery();
    }
}
