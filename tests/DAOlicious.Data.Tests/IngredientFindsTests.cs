using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>finds_json (docs/features/hard-to-find.md): read into the detail, older files without it, and only fitting alternatives.</summary>
public sealed class IngredientFindsTests : IDisposable
{
    private const string Connection = "Data Source=test_finds_read;Mode=Memory;Cache=Shared";
    private const string Ingredients = """
        [{"raw":"200 g Sobanudeln","canonical_name":"sobanudeln","amount":200,"unit":"g","role":"Defining"},
         {"raw":"1 Prise Salz","canonical_name":"salz","amount":1,"unit":"Prise","role":"Garnish"}]
        """;
    private const string Finds = """
        [{"line":0,"key":"soba","what":"Japanische Buchweizennudeln.","what_names":{"en":"Japanese buckwheat noodles."},
          "where":"Asia-Laden.","alternatives":[
            {"to_display":"Reisnudeln","context":"Any","quality":"Noticeable","note":"",
             "remaining":{"histamine_class":"WellTolerated","freshness_dependent":false,"lactose":"None","contains":[],"may_contain":[]}},
            {"to_display":"Spaghetti","context":"Any","quality":"Noticeable","note":"",
             "remaining":{"histamine_class":"WellTolerated","freshness_dependent":false,"lactose":"None","contains":["Gluten","Wheat"],"may_contain":[]}},
            {"to_display":"Ohne Last","context":"Any","quality":"Noticeable","note":""}]}]
        """;

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public IngredientFindsTests()
    {
        _keepAlive.Open();
    }

    public void Dispose() => _keepAlive.Dispose();

    private void Create(bool withColumn)
    {
        using var cmd = _keepAlive.CreateCommand();
        var column = withColumn ? ", finds_json TEXT" : string.Empty;
        var value = withColumn ? ", finds_json" : string.Empty;
        var values = withColumn ? ", @finds" : string.Empty;
#pragma warning disable CA2100 // fixed test literals
        cmd.CommandText = $"""
            DROP TABLE IF EXISTS recipes;
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL{column});
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at{value})
            VALUES ('soba', 'Soba', 'manual', 0, 0, @ingredients, '[]', '2026-12-12'{values});
            """;
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("@ingredients", Ingredients);
        _ = cmd.Parameters.AddWithValue("@finds", Finds);
        _ = cmd.ExecuteNonQuery();
    }

    [Fact]
    public void StoredFinds_AreReadIntoTheDetail_AlternativesWithoutLoadDropped()
    {
        Create(withColumn: true);

        var find = Assert.Single(_query.GetById("soba")!.Finds!);
        Assert.Equal(0, find.Line);
        Assert.Equal("soba", find.Key);
        Assert.Equal("Asia-Laden.", find.Where);
        Assert.Equal(["Reisnudeln", "Spaghetti"], find.Alternatives.Select(a => a.ToDisplay));
        Assert.NotNull(_query.GetById("soba")!.FindAt(0));
        Assert.Null(_query.GetById("soba")!.FindAt(1));
    }

    [Fact]
    public void OldFileWithoutTheColumn_HasNoFinds()
    {
        Create(withColumn: false);

        Assert.Null(_query.GetById("soba")!.Finds);
    }

    [Fact]
    public void FittingAlternatives_DropThoseSomeoneAvoids()
    {
        Create(withColumn: true);
        var find = _query.GetById("soba")!.Finds![0];
        var coeliac = IntoleranceSettings.Default with { Avoid = FoodTraits.Gluten };

        Assert.Equal(["Reisnudeln", "Spaghetti"], IngredientFinds.FittingAlternatives(find, [IntoleranceSettings.Default]).Select(a => a.ToDisplay));
        Assert.Equal(["Reisnudeln"], IngredientFinds.FittingAlternatives(find, [IntoleranceSettings.Default, coeliac]).Select(a => a.ToDisplay));
        Assert.Empty(IngredientFinds.FittingAlternatives(find, [IntoleranceSettings.Default with { NotTolerated = ["Reisnudeln"] }, coeliac]));
    }
}
