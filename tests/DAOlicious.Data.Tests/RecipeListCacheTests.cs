using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The list keeps its parsed rows in memory until the database file changes
/// (<c>SqliteRecipeQuery.Rows.cs</c>): reused while unchanged, read again after every write,
/// in WAL mode too, and after the file was swapped by a restore. Files written in the last
/// two seconds are "racily clean" and never cached, so tests that expect reuse age the files.
/// </summary>
public sealed class RecipeListCacheTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("daolicious-cache-").FullName;
    private string Db => Path.Combine(_dir, "recipes.db");
    private string ConnectionString => $"Data Source={Db}";

    public RecipeListCacheTests()
    {
        Create(Db);
        Insert(Db, "a", "Apfelkuchen", Verdict.Green);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Unchanged_file_reuses_the_parsed_rows()
    {
        Age();
        var query = new SqliteRecipeQuery(ConnectionString);

        var first = query.Query(RecipeFilter.Default);
        var second = query.Query(RecipeFilter.Default);

        // Same parsed ingredient array: the rows were not read and parsed a second time.
        Assert.Same(Assert.Single(first).Ingredients, Assert.Single(second).Ingredients);
    }

    [Fact]
    public void Unchanged_file_in_wal_mode_reuses_the_parsed_rows()
    {
        Execute(Db, "PRAGMA journal_mode=WAL");
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = query.Query(RecipeFilter.Default);
        Age();

        var first = query.Query(RecipeFilter.Default);
        // The pooled connection closing deletes the (empty) WAL: missing and empty count the same.
        SqliteConnection.ClearAllPools();
        var second = query.Query(RecipeFilter.Default);

        Assert.Same(Assert.Single(first).Ingredients, Assert.Single(second).Ingredients);
    }

    [Fact]
    public void A_freshly_written_file_is_read_again_until_it_settles()
    {
        var query = new SqliteRecipeQuery(ConnectionString);

        var first = query.Query(RecipeFilter.Default);
        var second = query.Query(RecipeFilter.Default);

        Assert.NotSame(Assert.Single(first).Ingredients, Assert.Single(second).Ingredients);
    }

    [Fact]
    public void A_write_in_the_same_tick_as_the_stamp_still_shows_up()
    {
        // Both states carry the same size and the same (recent) write time, as two commits
        // in one coarse kernel tick would: a racily clean stamp is never kept, so the second
        // state is read again.
        var tick = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(Db, tick);
        var length = new FileInfo(Db).Length;
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = Assert.Single(query.Query(RecipeFilter.Default));

        Execute(Db, "UPDATE recipes SET title = 'Apfelstrudel' WHERE id = 'a'");
        File.SetLastWriteTimeUtc(Db, tick);
        Assert.Equal(length, new FileInfo(Db).Length);

        Assert.Equal("Apfelstrudel", Assert.Single(query.Query(RecipeFilter.Default)).Title);
    }

    [Fact]
    public void A_write_by_another_connection_shows_up_on_the_next_request()
    {
        Age();
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = Assert.Single(query.Query(RecipeFilter.Default));

        Insert(Db, "b", "Birnenkompott", Verdict.Yellow);

        Assert.Equal(["Apfelkuchen", "Birnenkompott"], query.Query(RecipeFilter.Default).Select(r => r.Title));
    }

    [Fact]
    public void Translated_names_are_kept_until_a_translation_is_stored()
    {
        Execute(Db, "CREATE TABLE recipe_translations (recipe_id TEXT, lang TEXT, title TEXT, ingredients_json TEXT, instructions_json TEXT)");
        Age();
        var query = new SqliteRecipeQuery(ConnectionString);
        var (name, names) = Assert.Single(query.TranslatedIngredients());
        Assert.Same(names, Assert.Single(query.TranslatedIngredients()).Value);

        Execute(Db, """INSERT INTO recipe_translations VALUES ('a', 'en', 'A', '[{"text":"1 apple","item":"apple"}]', '[]')""");

        Assert.Equal(["apple"], query.TranslatedIngredients()[name]);
    }

    [Fact]
    public void Writes_in_wal_mode_show_up_too()
    {
        Execute(Db, "PRAGMA journal_mode=WAL");
        Age();
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = Assert.Single(query.Query(RecipeFilter.Default));

        Insert(Db, "b", "Birnenkompott", Verdict.Yellow);
        Assert.Equal(2, query.Query(RecipeFilter.Default).Count);

        Execute(Db, "DELETE FROM recipes WHERE id = 'a'");
        Assert.Equal("Birnenkompott", Assert.Single(query.Query(RecipeFilter.Default)).Title);
    }

    [Fact]
    public void A_restored_file_replaces_the_cached_rows()
    {
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = Assert.Single(query.Query(RecipeFilter.Default));

        var restored = Path.Combine(_dir, "restored.db");
        Create(restored);
        Insert(restored, "r", "Rüeblitorte", Verdict.Green);
        SqliteConnection.ClearAllPools();
        File.SetLastWriteTimeUtc(restored, File.GetLastWriteTimeUtc(Db).AddSeconds(5));
        File.Move(restored, Db, overwrite: true);

        Assert.Equal("Rüeblitorte", Assert.Single(query.Query(RecipeFilter.Default)).Title);
    }

    [Fact]
    public void Filters_and_party_rating_run_on_the_cached_rows()
    {
        Insert(Db, "c", "Tomatensuppe", Verdict.Red);
        var query = new SqliteRecipeQuery(ConnectionString);
        _ = query.Query(RecipeFilter.Default);

        Assert.Equal(2, query.Query(RecipeFilter.Default with { HideRed = false }).Count);
        Assert.Equal("Tomatensuppe", Assert.Single(query.Query(new RecipeFilter(HideRed: false, OnlyVerdict: Verdict.Red))).Title);
        // Per party the flags decide, not the stored verdict: no flags means green for everyone.
        var forParty = query.Query(new RecipeFilter(HideRed: false, Audience: [IntoleranceSettings.Default]));
        Assert.All(forParty, r => Assert.Equal(Verdict.Green, r.Verdict));
    }

    /// <summary>Moves the write times of the database and its WAL an hour back, out of the racy window.</summary>
    private void Age()
    {
        var past = DateTime.UtcNow.AddHours(-1);
        foreach (var file in new[] { Db, Db + "-wal" }.Where(File.Exists))
        {
            File.SetLastWriteTimeUtc(file, past);
        }
    }

    private static void Create(string db) => Execute(db, """
        CREATE TABLE recipes (
            id                  TEXT PRIMARY KEY,
            title               TEXT NOT NULL,
            source_url          TEXT NOT NULL,
            verdict             INTEGER NOT NULL,
            has_unfixable_core  INTEGER NOT NULL,
            ingredients_json    TEXT NOT NULL,
            flags_json          TEXT NOT NULL,
            instructions_json   TEXT NOT NULL DEFAULT '[]',
            prep_time_minutes   INTEGER,
            cook_time_minutes   INTEGER,
            rest_time_minutes   INTEGER,
            total_time_minutes  INTEGER,
            image_path          TEXT,
            ingested_at         TEXT NOT NULL
        )
        """);

    private static void Insert(string db, string id, string title, Verdict verdict) => Execute(db, $$"""
        INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
        VALUES ('{{id}}', '{{title}}', 'https://example.org/{{id}}', {{(int)verdict}}, 0,
                '[{"raw": "1 Apfel", "canonical_name": "apfel"}]', '[]', '2026-12-07T00:00:00Z')
        """);

    private static void Execute(string db, string sql)
    {
        using var conn = new SqliteConnection($"Data Source={db};Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // fixed test SQL
        cmd.CommandText = sql;
#pragma warning restore CA2100
        _ = cmd.ExecuteNonQuery();
    }
}
