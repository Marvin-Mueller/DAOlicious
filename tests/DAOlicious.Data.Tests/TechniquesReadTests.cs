using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>techniques_json (docs/features/techniques.md) is read into the detail; older files without the column read as none.</summary>
public sealed class TechniquesReadTests : IDisposable
{
    private const string Connection = "Data Source=test_techniques_read;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public TechniquesReadTests()
    {
        _keepAlive.Open();
    }

    public void Dispose() => _keepAlive.Dispose();

    private void Create(string column, string value)
    {
        using var cmd = _keepAlive.CreateCommand();
#pragma warning disable CA2100 // fixed test literals
        cmd.CommandText = $"""
            DROP TABLE IF EXISTS recipes;
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL{column});
            INSERT INTO recipes VALUES ('pasta', 'Pasta', 'manual', 0, 0, '[]', '[]', '["Pasta al dente kochen."]', NULL, NULL, NULL, NULL, NULL, '2026-12-08'{value});
            """;
#pragma warning restore CA2100
        _ = cmd.ExecuteNonQuery();
    }

    [Fact]
    public void StoredTags_AreReadIntoTheDetail()
    {
        Create(", techniques_json TEXT", """, '[{"step":0,"at":6,"id":"al-dente"}]'""");

        Assert.Equal([new StepTechnique(0, 6, "al-dente")], _query.GetById("pasta")!.Techniques);
    }

    [Fact]
    public void OldFileWithoutTheColumn_HasNone()
    {
        Create("", "");

        Assert.Empty(_query.GetById("pasta")!.Techniques!);
    }
}
