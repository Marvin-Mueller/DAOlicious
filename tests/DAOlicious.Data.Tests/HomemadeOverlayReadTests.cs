using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Homemade ingredients (ADR 0073): the list and the recipe page read the household's overlay
/// row in place of the shared flags; another household and a file without the table read the
/// shared row as before.
/// </summary>
public sealed class HomemadeOverlayReadTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-homemade-").FullName;
    private string Cs => $"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False";

    private const string StockFlag = """
        [{"display_name":"Gemüsebouillon","role":"supporting","histamine_class":"Avoid","mechanisms":[],
          "freshness_dependent":false,"lactose":"None","suggested_substitution":null,"canonical_name":"gemüsebouillon"}]
        """;

    private const string CarriedFlag = """
        [{"display_name":"Tomate","role":"supporting","histamine_class":"Avoid","mechanisms":[],
          "freshness_dependent":false,"lactose":"None","suggested_substitution":null,"canonical_name":"tomate","via":"stock"}]
        """;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void Create(string? overlayFlags)
    {
        using var conn = new SqliteConnection(Cs);
        conn.Open();
        conn.Execute("""
            CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER, ingested_at TEXT NOT NULL)
            """);
        using (var insert = conn.CreateCommand())
        {
            insert.CommandText = """
                INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, flags_version, ingested_at)
                VALUES ('soup', 'Suppe', 'manual', 1, 0, '[]', @flags, @version, '2026-12-20')
                """;
            _ = insert.Parameters.AddWithValue("@flags", StockFlag);
            _ = insert.Parameters.AddWithValue("@version", RecipeDbSchema.FlagsVersion);
            _ = insert.ExecuteNonQuery();
        }

        conn.Execute("CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL)");
        conn.Execute("INSERT INTO recipe_households VALUES ('soup', 'home', 'x'), ('soup', 'family-2', 'x')");
        if (overlayFlags is null)
        {
            return;
        }

        conn.Execute("""
            CREATE TABLE recipe_homemade_flags (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL,
                flags_json TEXT NOT NULL DEFAULT '[]', flags_version INTEGER, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL DEFAULT 0, links_stamp TEXT NOT NULL)
            """);
        using var overlay = conn.CreateCommand();
        overlay.CommandText = "INSERT INTO recipe_homemade_flags VALUES ('soup', 'home', @flags, @version, @verdict, 0, 's')";
        _ = overlay.Parameters.AddWithValue("@flags", overlayFlags);
        _ = overlay.Parameters.AddWithValue("@version", RecipeDbSchema.FlagsVersion);
        _ = overlay.Parameters.AddWithValue("@verdict", overlayFlags == "[]" ? 0 : 1);
        _ = overlay.ExecuteNonQuery();
    }

    private RecipeListItem Item(string household) =>
        Assert.Single(new SqliteRecipeQuery(Cs, household).Query(new RecipeFilter(HideRed: false)));

    private RecipeListItem ItemFor(string household) =>
        Assert.Single(new SqliteRecipeQuery(Cs, household)
            .Query(new RecipeFilter(HideRed: false, Audience: [IntoleranceSettings.Default])));

    [Fact]
    public void List_ReadsTheHouseholdsOverlay()
    {
        Create("[]");

        Assert.Equal(Verdict.Green, Item(RecipeHouseholds.Home).Verdict);
        Assert.Equal(Verdict.Green, ItemFor(RecipeHouseholds.Home).Verdict);
    }

    [Fact]
    public void AnotherHousehold_ReadsTheSharedRow()
    {
        Create("[]");

        Assert.NotEqual(Verdict.Green, Item("family-2").Verdict);
        Assert.NotEqual(Verdict.Green, ItemFor("family-2").Verdict);
    }

    [Fact]
    public void FileWithoutTheTable_ReadsTheSharedRow()
    {
        Create(null);

        Assert.NotEqual(Verdict.Green, Item(RecipeHouseholds.Home).Verdict);
        Assert.NotNull(new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).GetById("soup"));
    }

    [Fact]
    public void RecipePage_ReadsTheOverlay_WithVia()
    {
        Create(CarriedFlag);

        var detail = new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).GetById("soup")!;
        var shared = new SqliteRecipeQuery(Cs, "family-2").GetById("soup")!;

        var carried = Assert.Single(detail.Flags);
        Assert.Equal("tomate", carried.CanonicalName);
        Assert.Equal("stock", carried.Via);
        Assert.False(detail.HasLegacyFlags);
        Assert.Equal("gemüsebouillon", Assert.Single(shared.Flags).CanonicalName);
        Assert.Null(shared.Flags[0].Via);
    }

    [Fact]
    public void Links_AreTheHouseholdsOwn_WithTheLinkedTitle()
    {
        Create(null);
        using (var conn = new SqliteConnection(Cs))
        {
            conn.Open();
            conn.Execute("""
                CREATE TABLE homemade_links (household_id TEXT NOT NULL, canonical_name TEXT NOT NULL,
                    recipe_id TEXT NOT NULL, linked_at TEXT NOT NULL, PRIMARY KEY (household_id, canonical_name))
                """);
            conn.Execute("""
                INSERT INTO homemade_links VALUES ('home', 'gemüsebouillon', 'soup', 'x'),
                    ('family-2', 'pesto', 'soup', 'x'), ('home', 'pesto', 'gone', 'x'),
                    ('family-3', 'pesto', 'soup', 'x')
                """);
        }

        var link = Assert.Single(new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).HomemadeLinks());

        Assert.Equal(new StoredHomemadeLink("gemüsebouillon", "soup", "Suppe"), link);
        Assert.Equal("pesto", Assert.Single(new SqliteRecipeQuery(Cs, "family-2").HomemadeLinks()).CanonicalName);
        // family-3 has no membership for "soup": its link leads nowhere it may go.
        Assert.Empty(new SqliteRecipeQuery(Cs, "family-3").HomemadeLinks());
    }

    [Fact]
    public void Links_FileWithoutTheTable_IsEmpty()
    {
        Create(null);

        Assert.Empty(new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).HomemadeLinks());
    }

    [Theory]
    [InlineData("Gemüsebouillon", "  gemüsebouillon ")]
    [InlineData("Griechischer   Joghurt", "griechischer joghurt")]
    [InlineData("Weißbrot", "Weissbrot")]
    public void Key_IgnoresCaseAndSpaces(string one, string other) =>
        Assert.Equal(StoredHomemadeLink.Key(one), StoredHomemadeLink.Key(other));
}
