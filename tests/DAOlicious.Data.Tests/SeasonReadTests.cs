using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>season_json (ADR 0039) is read into list rows and the detail; older files without the column stay neutral.</summary>
public sealed class SeasonReadTests : IDisposable
{
    private const string Connection = "Data Source=test_season_read;Mode=Memory;Cache=Shared";
    private const string Ingredients = """
        [{"raw":"500 g Spargel","canonical_name":"spargel","amount":500,"unit":"g","role":"Defining"},
         {"raw":"1 Prise Salz","canonical_name":"salz","amount":1,"unit":"Prise","role":"Garnish"}]
        """;

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public SeasonReadTests()
    {
        _keepAlive.Open();
    }

    public void Dispose() => _keepAlive.Dispose();

    private void Create(bool withColumn)
    {
        using var cmd = _keepAlive.CreateCommand();
        var column = withColumn ? ", season_json TEXT" : string.Empty;
        var value = withColumn ? ", season_json" : string.Empty;
        var values = withColumn ? ", '{\"CH\":{\"recipe\":56,\"lines\":{\"0\":56}}}'" : string.Empty;
        var neutral = withColumn ? ", NULL" : string.Empty;
#pragma warning disable CA2100 // fixed test literals
        cmd.CommandText = $"""
            DROP TABLE IF EXISTS recipes;
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL{column});
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at{value})
            VALUES ('spargel', 'Spargel', 'manual', 0, 0, @ingredients, '[]', '2026-12-08'{values}),
                   ('plain', 'Ohne', 'manual', 0, 0, @ingredients, '[]', '2026-12-08'{neutral});
            """;
#pragma warning restore CA2100
        _ = cmd.Parameters.AddWithValue("@ingredients", Ingredients);
        _ = cmd.ExecuteNonQuery();
    }

    [Fact]
    public void StoredMasks_AreReadIntoListAndDetail()
    {
        Create(withColumn: true);

        var row = _query.Query(new RecipeFilter()).Single(r => r.Id == "spargel");
        Assert.True(row.Season!.InSeason(5));
        Assert.False(row.Season.InSeason(11));
        var detail = _query.GetById("spargel")!;
        Assert.True(detail.Season!.LineInSeason(0, 4));
        Assert.False(detail.Season.LineInSeason(1, 4));
        Assert.Null(_query.GetById("plain")!.Season);
    }

    [Fact]
    public void OldFileWithoutTheColumn_IsNeutral()
    {
        Create(withColumn: false);

        Assert.Null(_query.Query(new RecipeFilter()).Single(r => r.Id == "spargel").Season);
        Assert.Null(_query.GetById("spargel")!.Season);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{\"DE\":{\"recipe\":1}}")]
    [InlineData("{\"CH\":{\"lines\":{\"x\":1}}}")]
    [InlineData("not json")]
    public void Parse_MissingOrBroken_IsNull(string? json) => Assert.Null(RecipeSeason.Parse(json));

    [Fact]
    public void Parse_OnlyNonDefiningSeasonalLines_IsNeverInSeason()
    {
        var season = RecipeSeason.Parse("""{"CH":{"lines":{"2":4095}}}""")!;
        Assert.False(season.InSeason(6));
        Assert.True(season.LineInSeason(2, 6));
    }
}
