using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Split points per line stamped at ingest (ADR 0076): read from ingredients_json; old rows and unknown values have none.</summary>
public sealed class IngredientSplitTests : IDisposable
{
    private const string Db = "Data Source=test_split;Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _connection;

    public IngredientSplitTests()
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
            "VALUES ('p', 'Pasta', 'https://example.org/p', 1, 0, @i, '[]', '2026-12-11')",
            new
            {
                i = """
                    [ { "raw": "150 g Crème fraîche", "canonical_name": "crème fraîche", "role": "Supporting", "split": { "step": 4, "at": "pot" } },
                      { "raw": "50 g Gouda", "canonical_name": "gouda", "role": "Supporting", "split": { "step": 3, "at": "dish" } },
                      { "raw": "Petersilie", "canonical_name": "petersilie", "role": "Garnish", "split": { "step": 5, "at": "serve" } },
                      { "raw": "250 g Pasta", "canonical_name": "pasta", "role": "Defining" },
                      { "raw": "1 Zwiebel", "canonical_name": "zwiebel", "role": "Supporting", "split": { "step": 2, "at": "later" } },
                      { "raw": "1 Knoblauchzehe", "canonical_name": "knoblauch", "role": "Supporting", "split": { "step": 0, "at": "pot" } } ]
                    """,
            });
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    [Fact]
    public void SplitPoints_AreRead_AndMissingOrUnknownOnesAreNone()
    {
        var lines = new SqliteRecipeQuery(Db).GetById("p")!.Ingredients;

        Assert.Equal(
            [new SplitPoint(4, SplitKind.Pot), new SplitPoint(3, SplitKind.Dish), new SplitPoint(5, SplitKind.Serve), null, null, null],
            lines.Select(l => l.Split));
    }
}
