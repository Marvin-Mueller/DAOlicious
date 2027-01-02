using DAOlicious.Data;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Taste tags per line stamped at ingest (docs/features/kids.md point 4): read from ingredients_json, old rows without them.</summary>
public sealed class IngredientTastesTests : IDisposable
{
    private const string Db = "Data Source=test_tastes;Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _connection;

    public IngredientTastesTests()
    {
        _connection = new SqliteConnection(Db);
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL)
            """);
        _connection.Execute(
            "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at) " +
            "VALUES ('c', 'Chili', 'https://example.org/c', 0, 0, @i, '[]', '2026-12-08')",
            new
            {
                i = """
                    [ { "raw": "1 Chilischote", "canonical_name": "chilischote", "role": "Supporting", "tastes": ["hot"] },
                      { "raw": "200 g Reis", "canonical_name": "reis", "role": "Defining" },
                      { "raw": "1 Prise Salz", "canonical_name": "salz", "role": "Supporting", "tastes": [] } ]
                    """,
            });
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    [Fact]
    public void Tastes_AreRead_AndOldLinesHaveNone()
    {
        var lines = new SqliteRecipeQuery(Db).GetById("c")!.Ingredients;

        Assert.Equal([true, false, false], lines.Select(l => l.Hot));
        Assert.Equal(["hot"], lines[0].Tastes);
        Assert.Null(lines[1].Tastes);
        Assert.Null(lines[2].Tastes);
    }

    [Fact]
    public void ListItem_IsHot_WhenALineWasStampedHot()
    {
        var item = Assert.Single(new SqliteRecipeQuery(Db).Query(new RecipeFilter()));

        Assert.True(item.Hot);
    }
}
