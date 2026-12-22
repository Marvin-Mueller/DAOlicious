using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Rows of an older or broken ingest are read cautiously: a missing field never makes an
/// ingredient or a substitute look more tolerable than it is, and a value this app does not
/// understand counts as not there.
/// </summary>
public sealed class PartialRowsReadTests : IDisposable
{
    private const string Connection = "Data Source=test_partial_rows;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public PartialRowsReadTests()
    {
        _keepAlive.Open();
    }

    /// <inheritdoc/>
    public void Dispose() => _keepAlive.Dispose();

    private RecipeDetail Read(string ingredients = "[]", string flags = "[]", string steps = "[]")
    {
        using var cmd = _keepAlive.CreateCommand();
        cmd.CommandText = """
            DROP TABLE IF EXISTS recipes;
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL);
            INSERT INTO recipes VALUES ('r', 'Suppe', 'manual', 0, 0, $ingredients, $flags, $steps, NULL, NULL, NULL, NULL, NULL, '2026-12-08');
            """;
        _ = cmd.Parameters.AddWithValue("$ingredients", ingredients);
        _ = cmd.Parameters.AddWithValue("$flags", flags);
        _ = cmd.Parameters.AddWithValue("$steps", steps);
        _ = cmd.ExecuteNonQuery();
        return _query.GetById("r")!;
    }

    [Fact]
    public void ASubstituteWithoutItsLoad_CountsAsTheWorst()
    {
        var flag = Assert.Single(Read(flags: """[{"suggested_substitution":{"remaining":{}},"alternatives":[{},null]}]""").Flags);

        var load = flag.SuggestedSubstitution!.Remaining!;
        Assert.Equal("Avoid", load.HistamineClass);
        Assert.Equal("High", load.Lactose);
        Assert.Null(Assert.Single(flag.Alternatives!).Remaining);
        Assert.Equal("Supporting", flag.Role);
    }

    [Fact]
    public void ALineWithoutFields_IsStillALine()
    {
        var lines = Read("""[{},{"raw":"1 Zwiebel","icon":"Onion!","tastes":[],"split":{"step":2,"at":"shelf"}},{"split":{"step":0,"at":"pot"}},{"split":{"step":1}}]""").Ingredients;

        Assert.Equal(["", "1 Zwiebel", "", ""], lines.Select(l => l.RawText));
        Assert.All(lines, l =>
        {
            Assert.Equal("Supporting", l.Role);
            Assert.Null(l.Split);
            Assert.Null(l.Icon);
            Assert.Null(l.Tastes);
        });
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("null", "null", "null")]
    [InlineData("{", "{", "{")]
    public void UnreadableColumns_ReadAsEmpty(string ingredients, string flags, string steps)
    {
        var recipe = Read(ingredients, flags, steps);

        Assert.Empty(recipe.Ingredients);
        Assert.Empty(recipe.Flags);
        Assert.Empty(recipe.Instructions);
    }

    [Fact]
    public void AUnitChangeThatCannotBeCounted_IsDropped()
    {
        const string flags = """[{"alternatives":[{"to_display":"Haferrahm","ratio":0,"product":" ","units":[{"per":1,"amount":1,"unit":"EL"},{"from":["ml"],"per":0,"amount":1,"unit":"EL"},{"from":["ml"],"per":1,"amount":1,"unit":" "}]}]}]""";

        var substitute = Assert.Single(Assert.Single(Read(flags: flags).Flags).Alternatives!);

        Assert.Null(substitute.Units);
        Assert.Null(substitute.Ratio);
        Assert.Null(substitute.Product);
    }
}
