using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>step_tags_json (docs/features/kids.md point 5) is read into the detail; older files without the column read as none.</summary>
public sealed class StepTagsReadTests : IDisposable
{
    private const string Connection = "Data Source=test_step_tags_read;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public StepTagsReadTests()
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
            INSERT INTO recipes VALUES ('pasta', 'Pasta', 'manual', 0, 0, '[]', '[]', '["Salat waschen.", "Speck braten."]', NULL, NULL, NULL, NULL, NULL, '2026-12-08'{value});
            """;
#pragma warning restore CA2100
        _ = cmd.ExecuteNonQuery();
    }

    [Fact]
    public void StoredTags_AreReadIntoTheDetail()
    {
        Create(", step_tags_json TEXT", """, '[["kids"], []]'""");

        var tags = _query.GetById("pasta")!.StepTags!;

        Assert.True(tags.Has(0, StepTags.Kids));
        Assert.False(tags.Has(1, StepTags.Kids));
        Assert.False(tags.Has(2, StepTags.Kids));
        Assert.True(tags.Any(StepTags.Kids));
    }

    [Fact]
    public void OldFileWithoutTheColumn_HasNone()
    {
        Create("", "");

        Assert.False(_query.GetById("pasta")!.StepTags!.Any(StepTags.Kids));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"kids\": true}")]
    [InlineData("[\"kids\", 3, null]")]
    public void UnreadableValues_CountAsNoTags(string? json) =>
        Assert.False(StepTags.Parse(json).Any(StepTags.Kids));

    [Fact]
    public void AVariantDropsTheBaseStepTags()
    {
        Create(", step_tags_json TEXT", """, '[["kids"]]'""");
        var original = _query.GetById("pasta")!;
        var variant = new StoredVariant("Default", "", DAOlicious.Domain.Verdict.Green, [], [], ["Neu"], [], null, null, null, null, false, "h", "2026-12-08");

        Assert.Null(variant.On(original).StepTags);
    }

    [Theory]
    [InlineData("""[["kids"], ["oven"]]""", true)]
    [InlineData("""[["kids"], []]""", false)]
    [InlineData("[]", null)]
    [InlineData(null, null)]
    public void NeedsOven_IsUnknownWithoutStoredSteps(string? json, bool? expected) =>
        Assert.Equal(expected, StepTags.Parse(json).NeedsOven());
}
