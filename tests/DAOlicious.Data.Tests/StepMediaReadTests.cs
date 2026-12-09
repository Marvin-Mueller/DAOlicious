using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>step_media_json (docs/features/step-media.md, wish 41b) is read into the detail; older files and misaligned lists read as none.</summary>
public sealed class StepMediaReadTests : IDisposable
{
    private const string Connection = "Data Source=test_step_media_read;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public StepMediaReadTests()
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
            INSERT INTO recipes VALUES ('brot', 'Brot', 'https://example.org/brot', 0, 0, '[]', '[]', '["Kneten.", "Backen."]', NULL, NULL, NULL, NULL, NULL, '2026-12-08'{value});
            """;
#pragma warning restore CA2100
        _ = cmd.ExecuteNonQuery();
    }

    [Fact]
    public void StoredMedia_AreReadIntoTheDetail()
    {
        Create(", step_media_json TEXT", """, '[{"image":null,"video":null},{"image":"/recipe-images/brot-s2.jpg","video":"https://v.example.org/2"}]'""");

        var media = _query.GetById("brot")!.StepMedia!;

        Assert.Equal([new StepMedia(null, null), new StepMedia("/recipe-images/brot-s2.jpg", "https://v.example.org/2")], media);
        Assert.Null(StepMedia.At(media, 0, 2));
        Assert.Equal("/recipe-images/brot-s2.jpg", StepMedia.At(media, 1, 2)!.Image);
    }

    [Fact]
    public void OldFileWithoutTheColumn_HasNone()
    {
        Create("", "");

        Assert.Empty(_query.GetById("brot")!.StepMedia!);
    }

    [Fact]
    public void MisalignedList_IsIgnored()
    {
        Create(", step_media_json TEXT", """, '[{"image":"/recipe-images/brot-s1.jpg","video":null}]'""");

        Assert.Empty(_query.GetById("brot")!.StepMedia!);
    }

    [Theory]
    [InlineData("/recipe-images/../profiles.json", "javascript:alert(1)")]
    [InlineData("https://evil.example.org/x.jpg", "ftp://x.example.org/v")]
    [InlineData("/recipe-images/a\\b.jpg", "not a link")]
    public void UnexpectedPathsAndLinks_AreDropped(string image, string video)
    {
        var json = $$"""[{"image":{{System.Text.Json.JsonSerializer.Serialize(image)}},"video":{{System.Text.Json.JsonSerializer.Serialize(video)}}}]""";

        Assert.Equal([new StepMedia(null, null)], StepMedia.Parse(json, 1));
    }

    [Fact]
    public void UnreadableValue_ReadsAsNone() => Assert.Empty(StepMedia.Parse("{broken", 1));

    [Fact]
    public void ShownStepsThatNoLongerAlign_ShowNothing()
    {
        IReadOnlyList<StepMedia> media = [new("/recipe-images/brot-s1.jpg", null)];

        Assert.Null(StepMedia.At(media, 0, 2));
        Assert.NotNull(StepMedia.At(media, 0, 1));
    }
}
