using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The ingest switches recipes.db to write-ahead logging (plan auto-2026-12-07-sqlite-wal);
/// the app's read paths and the backup snapshot must keep working on such a file.
/// </summary>
public sealed class WalDatabaseTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-wal-").FullName;
    private string Db => Path.Combine(_dir, "recipes.db");

    public WalDatabaseTests()
    {
        using var conn = new SqliteConnection($"Data Source={Db};Pooling=False");
        conn.Open();
        conn.Execute("PRAGMA journal_mode=WAL");
        conn.Execute("CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL)");
        conn.Execute("INSERT INTO recipes VALUES ('a', 'Gratin'), ('b', 'Suppe')");
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Snapshot_ReadsAWalDatabase_WithoutItsSideFiles()
    {
        // The last connection closed: SQLite removed -wal and -shm, as after a restart.
        Assert.False(File.Exists(Db + "-wal"));

        Assert.Equal(2, DatabaseSnapshot.CountRecipes(Db));
    }

    [Fact]
    public void Snapshot_SeesCommittedRows_WhileAWriterHoldsTheDatabase()
    {
        using var writer = new SqliteConnection($"Data Source={Db};Pooling=False");
        writer.Open();
        writer.Execute("BEGIN EXCLUSIVE");
        writer.Execute("INSERT INTO recipes VALUES ('c', 'Salat')");

        var copy = Path.Combine(_dir, "copy.db");
        DatabaseSnapshot.CopyTo(Db, copy);

        Assert.Equal(2, DatabaseSnapshot.CountRecipes(copy));
        writer.Execute("COMMIT");
        Assert.Equal(3, DatabaseSnapshot.CountRecipes(Db));
    }
}
