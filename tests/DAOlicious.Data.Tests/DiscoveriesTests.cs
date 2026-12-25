using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Reading what the nightly search stored (ADR 0094).</summary>
public sealed class DiscoveriesTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-finds-").FullName;
    private string ConnectionString => $"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False";

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void AFile_FromBeforeTheTable_HasNoFinds()
    {
        Assert.Empty(new SqliteDiscoveries(ConnectionString).All());
    }

    [Fact]
    public void AFind_IsReadWithLinesAndFlags_NewestFirst()
    {
        CreateTable();
        Insert("old", "2026-12-20");
        Insert("new", "2026-12-24", flags: """[{"display_name": "Tomate", "role": "Defining", "histamine_class": "Avoid", "canonical_name": "tomate"}]""");

        var finds = new SqliteDiscoveries(ConnectionString).All();

        Assert.Equal(["new", "old"], finds.Select(f => f.Id));
        Assert.Equal(new DateOnly(2026, 12, 24), finds[0].FoundOn);
        Assert.Equal("Tomate", Assert.Single(finds[0].Flags).DisplayName);
        var line = Assert.Single(finds[0].Lines);
        Assert.Equal(("tomate", "Defining"), (line.CanonicalName, line.Role));
    }

    [Fact]
    public void AFind_RatedInAnotherFormat_IsLeftOut()
    {
        CreateTable();
        Insert("a", "2026-12-24", version: RecipeDbSchema.FlagsVersion - 1);

        Assert.Empty(new SqliteDiscoveries(ConnectionString).All());
    }

    [Theory]
    [InlineData("not json", "[]")]
    [InlineData("{}", "[]")]
    [InlineData("[]", "not json")]
    public void AFind_ThatCannotBeRead_IsLeftOutInsteadOfLookingHarmless(string lines, string flags)
    {
        CreateTable();
        Insert("a", "2026-12-24", lines: lines, flags: flags);

        Assert.Empty(new SqliteDiscoveries(ConnectionString).All());
    }

    private void CreateTable()
    {
        using var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        conn.Execute("""
            CREATE TABLE discoveries (id TEXT PRIMARY KEY, source_url TEXT, portal TEXT, title TEXT,
                total_time_minutes INTEGER, lines_json TEXT, flags_json TEXT, flags_version INTEGER, found_on TEXT)
            """);
    }

    private void Insert(
        string id, string day, int version = RecipeDbSchema.FlagsVersion,
        string lines = """[{"canonical_name": "tomate", "role": "Defining"}]""", string flags = "[]")
    {
        using var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO discoveries VALUES ($id, 'https://example.org/' || $id, 'Fooby', 'Suppe', NULL, $lines, $flags, $version, $day)";
        _ = cmd.Parameters.AddWithValue("$id", id);
        _ = cmd.Parameters.AddWithValue("$lines", lines);
        _ = cmd.Parameters.AddWithValue("$flags", flags);
        _ = cmd.Parameters.AddWithValue("$version", version);
        _ = cmd.Parameters.AddWithValue("$day", day);
        _ = cmd.ExecuteNonQuery();
    }
}
