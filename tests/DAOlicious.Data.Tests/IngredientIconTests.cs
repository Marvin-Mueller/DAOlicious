using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Drawn ingredient icons stamped at ingest (docs/features/ingredient-icons.md): read from the stored JSON, carried into the adapted view.</summary>
public sealed class IngredientIconTests : IDisposable
{
    private const string Db = "Data Source=test_icons;Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _connection;

    public IngredientIconTests()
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
            "VALUES ('g', 'Gratin', 'https://example.org/g', 1, 0, @i, @f, '2026-12-12')",
            new
            {
                i = """
                    [ { "raw": "800 g Kartoffeln", "canonical_name": "kartoffel", "role": "Defining", "icon": "potato" },
                      { "raw": "200 ml Sahne", "canonical_name": "sahne", "role": "Supporting", "icon": "cream" },
                      { "raw": "1 Prise Muskat", "canonical_name": "muskatnuss", "role": "Supporting" },
                      { "raw": "1 Lorbeerblatt", "canonical_name": "lorbeer", "role": "Supporting", "icon": "../x.svg" } ]
                    """,
                f = """
                    [ { "display_name": "Sahne", "canonical_name": "sahne", "role": "Supporting", "histamine_class": "WellTolerated",
                        "mechanisms": [], "freshness_dependent": false, "lactose": "High",
                        "suggested_substitution": { "to_display": "Kokosmilch", "context": "Any", "quality": "Acceptable", "note": "", "icon": "can" } } ]
                    """,
            });
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    [Fact]
    public void Icons_AreRead_AndOnlyPlainIdsCount()
    {
        var recipe = new SqliteRecipeQuery(Db).GetById("g")!;

        Assert.Equal(["potato", "cream", null, null], recipe.Ingredients.Select(l => l.Icon));
        Assert.Equal("can", recipe.Flags[0].SuggestedSubstitution!.Icon);
    }

    [Fact]
    public void AdaptedLine_ShowsTheSubstitutesOwnIcon()
    {
        var recipe = new SqliteRecipeQuery(Db).GetById("g")! with { Verdict = Verdict.Yellow };

        var line = Assert.Single(AdaptedRecipe.For(recipe)!.Lines);

        Assert.Equal(1, line.Index);
        Assert.Equal("can", line.Icon);
    }
}
