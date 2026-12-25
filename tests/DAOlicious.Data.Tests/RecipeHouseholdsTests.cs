using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Recipes join a household by membership (ADR 0036 decision 5): each
/// household reads only its recipes from the shared DB, a row without memberships and every
/// row of a file from before schema 6 is household one's, and a purge removes the row only
/// when no household has it any more.
/// </summary>
public sealed class RecipeHouseholdsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-households-").FullName;
    private string Cs => $"Data Source={Path.Combine(_dir, "recipes.db")};Pooling=False";

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void Create(bool withMemberships = true)
    {
        using var conn = new SqliteConnection(Cs);
        conn.Open();
        conn.Execute("""
            CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL)
            """);
        foreach (var id in new[] { "ours", "theirs", "shared", "old" })
        {
            conn.Execute($"""
                INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, image_path, ingested_at)
                VALUES ('{id}', '{id}', 'manual', 0, 0, '[]', '[]', '/recipe-images/{id}.jpg', '2026-12-08')
                """);
        }

        if (withMemberships)
        {
            conn.Execute("CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL, PRIMARY KEY (recipe_id, household_id))");
            conn.Execute("""
                INSERT INTO recipe_households VALUES
                    ('ours', 'home', 'x'), ('theirs', 'family-2', 'x'), ('shared', 'home', 'x'), ('shared', 'family-2', 'x')
                """);
        }
    }

    private List<string> Ids(string? household) =>
        [.. new SqliteRecipeQuery(Cs, household).Query(new RecipeFilter(HideRed: false)).Select(r => r.Id).Order(StringComparer.Ordinal)];

    [Fact]
    public void Query_ShowsEachHouseholdItsMemberships_AndRowsWithoutAnyToHouseholdOne()
    {
        Create();

        Assert.Equal(["old", "ours", "shared"], Ids(RecipeHouseholds.Home));
        Assert.Equal(["shared", "theirs"], Ids("family-2"));
        Assert.Empty(Ids("family-3"));
        Assert.Equal(["old", "ours", "shared", "theirs"], Ids(null));
    }

    [Fact]
    public void Query_PerPersonPath_FiltersTheSameWay()
    {
        Create();
        var everyone = new SqliteRecipeQuery(Cs, "family-2")
            .Query(new RecipeFilter(HideRed: false, Audience: [DAOlicious.Domain.IntoleranceSettings.Default]));

        Assert.Equal(["shared", "theirs"], everyone.Select(r => r.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void GetById_FindsNoRecipeOfAnotherHousehold()
    {
        Create();

        Assert.Null(new SqliteRecipeQuery(Cs, "family-2").GetById("ours"));
        Assert.Null(new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).GetById("theirs"));
        Assert.NotNull(new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).GetById("old"));
        Assert.NotNull(new SqliteRecipeQuery(Cs, "family-2").GetById("shared"));
        Assert.Empty(new SqliteRecipeQuery(Cs, "family-2").Variants("ours"));
    }

    [Fact]
    public void IsShared_OnlyWhenAnotherHouseholdHasTheRecipeToo()
    {
        Create();
        var home = new SqliteRecipeQuery(Cs, RecipeHouseholds.Home);

        Assert.True(home.IsShared("shared"));
        Assert.True(new SqliteRecipeQuery(Cs, "family-2").IsShared("shared"));
        Assert.False(home.IsShared("ours"));
        Assert.False(home.IsShared("old"));
        Assert.False(new SqliteRecipeQuery(Cs).IsShared("shared"));
    }

    [Fact]
    public void FileFromBeforeMemberships_IsAllHouseholdOnes()
    {
        Create(withMemberships: false);

        Assert.Equal(["old", "ours", "shared", "theirs"], Ids(RecipeHouseholds.Home));
        Assert.Empty(Ids("family-2"));
        Assert.Null(new SqliteRecipeQuery(Cs, "family-2").GetById("ours"));
        Assert.Null(new SqliteRecipeCommands(Cs, "family-2").Delete("ours"));
        Assert.Equal("/recipe-images/ours.jpg", new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Delete("ours")?.ImagePath);
    }

    [Fact]
    public void Delete_SharedRecipe_OnlyLeavesTheHousehold_RowAndImageStay()
    {
        Create();

        var deletion = new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Delete("shared");

        Assert.Equal("shared", deletion?.Id);
        Assert.Null(deletion?.ImagePath);
        Assert.DoesNotContain("shared", Ids(RecipeHouseholds.Home));
        Assert.Contains("shared", Ids("family-2"));
    }

    [Fact]
    public void Delete_LastMembership_DeletesTheRow()
    {
        Create();

        var deletion = new SqliteRecipeCommands(Cs, "family-2").Delete("theirs");

        Assert.Equal("/recipe-images/theirs.jpg", deletion?.ImagePath);
        Assert.DoesNotContain("theirs", Ids(null));
    }

    [Fact]
    public void Delete_RowWithoutMemberships_IsHouseholdOnesToDelete()
    {
        Create();

        Assert.Null(new SqliteRecipeCommands(Cs, "family-2").Delete("old"));
        Assert.Null(new SqliteRecipeCommands(Cs, "family-2").Delete("ours"));
        Assert.Equal("old", new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Delete("old")?.Id);
        Assert.DoesNotContain("old", Ids(null));
    }

    [Fact]
    public void Delete_WithoutHousehold_DeletesTheRowOutright()
    {
        Create();

        Assert.Equal("shared", new SqliteRecipeCommands(Cs).Delete("shared")?.Id);
        Assert.DoesNotContain("shared", Ids(null));
    }

    [Fact]
    public void DeleteAll_RemovesTheHouseholdsRecipes_AndKeepsWhatOthersHave()
    {
        Create();

        var deletions = new SqliteRecipeCommands(Cs, "family-2").DeleteAll();

        Assert.Equal(["shared", "theirs"], deletions.Select(d => d.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["/recipe-images/theirs.jpg"], deletions.Select(d => d.ImagePath).OfType<string>());
        Assert.Empty(Ids("family-2"));
        Assert.Equal(["old", "ours", "shared"], Ids(RecipeHouseholds.Home));
        Assert.Equal(["old", "ours", "shared"], Ids(null));
    }

    [Fact]
    public void DeleteAll_RemovesTheHouseholdsLabelPhotos_AndKeepsOthers()
    {
        Create();
        using (var conn = new SqliteConnection(Cs))
        {
            conn.Open();
            conn.Execute("CREATE TABLE product_labels (household_id TEXT NOT NULL, barcode TEXT NOT NULL, saved_at TEXT NOT NULL)");
            conn.Execute("INSERT INTO product_labels VALUES ('family-2', '1', 'x'), ('home', '1', 'x')");
        }

        _ = new SqliteRecipeCommands(Cs, "family-2").DeleteAll();

        using var check = new SqliteConnection(Cs);
        check.Open();
        using var cmd = check.CreateCommand();
        cmd.CommandText = "SELECT group_concat(household_id) FROM product_labels";
        Assert.Equal("home", cmd.ExecuteScalar());
    }

    [Fact]
    public void DeleteAll_WorksOnAFileWithoutLabelPhotos()
    {
        Create();

        Assert.NotEmpty(new SqliteRecipeCommands(Cs, "family-2").DeleteAll());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RecipeHouseholds.Home)]
    public void DeleteAll_IsRefused_ForHouseholdOne(string? household)
    {
        Create();

        _ = Assert.Throws<InvalidOperationException>(() => new SqliteRecipeCommands(Cs, household).DeleteAll());
        Assert.Equal(["old", "ours", "shared", "theirs"], Ids(null));
    }

    [Fact]
    public void FindIngredient_CountsOnlyTheHouseholdsRecipes()
    {
        Create();
        using (var conn = new SqliteConnection(Cs))
        {
            conn.Open();
            const string Saffron = """[ { "raw": "1 g Safran", "canonical_name": "safran", "amount": 1, "unit": "g", "role": "Supporting" } ]""";
            conn.Execute($"UPDATE recipes SET ingredients_json = '{Saffron}' WHERE id IN ('theirs', 'shared')");
        }

        Assert.Equal(2, new SqliteRecipeQuery(Cs, "family-2").FindIngredient("Safran")?.RecipeCount);
        Assert.Equal(1, new SqliteRecipeQuery(Cs, RecipeHouseholds.Home).FindIngredient("Safran")?.RecipeCount);
        Assert.Null(new SqliteRecipeQuery(Cs, "family-3").FindIngredient("Safran"));

        var third = new SqliteRecipeQuery(Cs, "family-3");
        Assert.DoesNotContain(third.Ingredients(), i => i.CanonicalName == "safran");
        using (var conn = new SqliteConnection(Cs))
        {
            conn.Open();
            conn.Execute("INSERT INTO recipe_households (recipe_id, household_id, added_at) VALUES ('shared', 'family-3', '2026-01-01')");
        }

        Assert.Contains(third.Ingredients(), i => i.CanonicalName == "safran");
    }

    [Fact]
    public void Query_SameInstance_SeesANewMembership()
    {
        Create();
        var query = new SqliteRecipeQuery(Cs, "family-2");
        Assert.Equal(["shared", "theirs"], query.Query(new RecipeFilter(HideRed: false)).Select(r => r.Id).Order(StringComparer.Ordinal));

        using (var conn = new SqliteConnection(Cs))
        {
            conn.Open();
            conn.Execute("INSERT INTO recipe_households VALUES ('ours', 'family-2', 'y')");
        }

        Assert.Equal(["ours", "shared", "theirs"], query.Query(new RecipeFilter(HideRed: false)).Select(r => r.Id).Order(StringComparer.Ordinal));
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Share_AddsTheOtherHousehold_AndKeepsTheSender()
    {
        Create();

        Assert.True(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("ours", "family-2", Now));

        Assert.Contains("ours", Ids("family-2"));
        Assert.Contains("ours", Ids(RecipeHouseholds.Home));
        Assert.True(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("ours", "family-2", Now));
    }

    [Fact]
    public void Share_AnUnclaimedRow_StaysHouseholdOnes()
    {
        Create();

        Assert.True(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("old", "family-2", Now));

        Assert.Contains("old", Ids(RecipeHouseholds.Home));
        Assert.Contains("old", Ids("family-2"));
    }

    [Fact]
    public void Share_OnlyWhatTheSenderSees_AndNeverWithoutMemberships()
    {
        Create();
        Assert.False(new SqliteRecipeCommands(Cs, "family-2").Share("ours", "family-3", Now));
        Assert.False(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("gone", "family-2", Now));
        Assert.False(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("ours", RecipeHouseholds.Home, Now));
        Assert.Empty(Ids("family-3"));

        Dispose();
        _ = Directory.CreateDirectory(_dir);
        Create(withMemberships: false);
        Assert.False(new SqliteRecipeCommands(Cs, RecipeHouseholds.Home).Share("ours", "family-2", Now));
    }
}
