using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Written variants (ADR 0034) are read as the ingest stored them, never made.</summary>
public sealed class StoredVariantTests : IDisposable
{
    private const string Cs = "Data Source=test_stored_variants;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _connection = new(Cs);
    private readonly SqliteRecipeQuery _query = new(Cs);

    public StoredVariantTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER,
                ingested_at TEXT NOT NULL)
            """);
        _connection.Execute($$"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json,
                                 instructions_json, cook_time_minutes, image_path, flags_version, ingested_at)
            VALUES ('gratin', 'Gratin', 'manual', 1, 0,
                    '[{"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting"}]',
                    '[]', '["Mit Sahne backen."]', 40, '/recipe-images/gratin.jpg', {{RecipeDbSchema.FlagsVersion}}, 'x')
            """);
    }

    public void Dispose() => _connection.Dispose();

    private void CreateVariantsTable() => _connection.Execute("""
        CREATE TABLE recipe_variants (
            recipe_id TEXT NOT NULL, base TEXT NOT NULL, concerns TEXT NOT NULL,
            ingredients_json TEXT NOT NULL, instructions_json TEXT NOT NULL, flags_json TEXT NOT NULL,
            changes_json TEXT NOT NULL, verdict INTEGER NOT NULL, prep_time_minutes INTEGER,
            cook_time_minutes INTEGER, rest_time_minutes INTEGER, total_time_minutes INTEGER,
            flags_version INTEGER, rules_stamp TEXT, source_hash TEXT NOT NULL, written_at TEXT NOT NULL,
            PRIMARY KEY (recipe_id, base, concerns))
        """);

    private void InsertVariant(string changes = """[{"kind":"new_ingredient","where":1,"reason":"Bindet."},{"kind":"time","where":-1,"reason":"Länger."}]""") =>
        _connection.Execute($$"""
            INSERT INTO recipe_variants VALUES ('gratin', 'original', '0=Hafersahne',
                '[{"raw":"200 ml Hafersahne","canonical_name":"hafersahne","amount":200,"unit":"ml","role":"Supporting","replaces":0},
                  {"raw":"1 TL Maisstärke","canonical_name":"maisstärke","amount":1,"unit":"TL","role":"Supporting","replaces":-1}]',
                '["Hafersahne mit Stärke verrühren und 45 Minuten backen."]', '[]', @changes, 0,
                NULL, 45, NULL, NULL, {{RecipeDbSchema.FlagsVersion}}, 's', 'hash', '2026-12-08T10:00:00+00:00')
            """, new { changes });

    [Fact]
    public void Variants_WithoutTheTable_AreEmpty() =>
        Assert.Empty(_query.Variants("gratin"));

    [Fact]
    public void Variants_ReadLinesStepsChangesAndTimes()
    {
        CreateVariantsTable();
        InsertVariant();

        var variant = Assert.Single(_query.Variants("gratin"));

        Assert.Equal("original", variant.Base);
        Assert.Equal("0=Hafersahne", variant.SwapKey);
        Assert.Equal("original|0=Hafersahne", variant.Key);
        Assert.Equal(Verdict.Green, variant.Verdict);
        Assert.Equal([0, -1], variant.Ingredients.Select(l => l.Replaces));
        Assert.True(variant.Ingredients[1].IsNew);
        Assert.Equal("hafersahne", variant.Ingredients[0].Line.CanonicalName);
        Assert.Equal(["new_ingredient", "time"], variant.Changes.Select(c => c.Kind));
        Assert.Equal(45, variant.CookTimeMinutes);
        Assert.False(variant.HasLegacyFlags);
        Assert.Equal("hash", variant.SourceHash);
        Assert.Empty(_query.Variants("other"));
    }

    [Fact]
    public void Variants_BrokenChanges_AreReadAsNone()
    {
        CreateVariantsTable();
        InsertVariant(changes: "not json");

        Assert.Empty(Assert.Single(_query.Variants("gratin")).Changes);
    }

    [Fact]
    public void On_KeepsTheBaseIdentity_AndTakesTheVariantText()
    {
        CreateVariantsTable();
        InsertVariant();
        var original = _query.GetById("gratin")!;

        var detail = Assert.Single(_query.Variants("gratin")).On(original);

        Assert.Equal(original.Id, detail.Id);
        Assert.Equal(original.ImagePath, detail.ImagePath);
        Assert.Equal(Verdict.Green, detail.Verdict);
        Assert.Equal(2, detail.Ingredients.Count);
        Assert.Equal(45, detail.CookTimeMinutes);
        Assert.Equal("Hafersahne mit Stärke verrühren und 45 Minuten backen.", Assert.Single(detail.Instructions));
    }

    [Fact]
    public void SwapKeyOf_MatchesTheIngestFormat() =>
        Assert.Equal("1=Hafersahne|4=Reismehl", StoredVariant.SwapKeyOf([(4, "Reismehl"), (1, "Hafersahne")]));

    [Fact]
    public void SwapKeyOf_TrimsTheSubstitute_LikeTheIngest() =>
        Assert.Equal("1=Hafersahne", StoredVariant.SwapKeyOf([(1, " Hafersahne ")]));

    [Fact]
    public void Variants_NullEntriesInChanges_AreSkipped()
    {
        CreateVariantsTable();
        InsertVariant(changes: """[null, {"kind":"time","where":-1,"reason":"Länger."}]""");

        Assert.Equal(["time"], Assert.Single(_query.Variants("gratin")).Changes.Select(c => c.Kind));
    }

    [Fact]
    public void On_DropsThePerPersonStateOfTheOriginal()
    {
        CreateVariantsTable();
        InsertVariant();
        var original = _query.GetById("gratin")! with { ToleratedFlags = [], SmallAmountFlags = [] };

        var detail = Assert.Single(_query.Variants("gratin")).On(original);

        Assert.Null(detail.ToleratedFlags);
        Assert.Null(detail.SmallAmountFlags);
    }
}
