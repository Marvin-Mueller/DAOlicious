using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Our version everywhere (wish 43b stage 3, docs/features/our-version.md point 4 and 5): the list row
/// takes title, verdict and lines from the household's own version, and the recipe page says when
/// the original changed after our version was made from it.
/// </summary>
public sealed class OwnVersionListTests : IDisposable
{
    private const string Cs = "Data Source=test_own_version_list;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _connection = new(Cs);

    public OwnVersionListTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER,
                servings INTEGER, ingested_at TEXT NOT NULL, source_hash TEXT)
            """);
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json,
                                 instructions_json, cook_time_minutes, flags_version, servings, ingested_at, source_hash)
            VALUES ('gratin', 'Gratin', 'https://example.org/g', 1, 0,
                    '[{"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting"}]',
                    '[]', '["Mit Sahne backen."]', 40, 6, 4, 'x', 'hash-now'),
                   ('apfel', 'Apfelkuchen', 'https://example.org/a', 0, 0, '[]', '[]', '[]', NULL, 6, 4, 'x', 'hash-a')
            """);
        _connection.Execute("CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL, PRIMARY KEY (recipe_id, household_id))");
        _connection.Execute("""
            INSERT INTO recipe_households VALUES ('gratin', 'home', 'x'), ('gratin', 'family-2', 'x'),
                                                 ('apfel', 'home', 'x'), ('apfel', 'family-2', 'x')
            """);
        _connection.Execute("""
            CREATE TABLE recipe_variants (
                recipe_id TEXT NOT NULL, base TEXT NOT NULL, concerns TEXT NOT NULL,
                ingredients_json TEXT NOT NULL, instructions_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                changes_json TEXT NOT NULL, verdict INTEGER NOT NULL, prep_time_minutes INTEGER,
                cook_time_minutes INTEGER, rest_time_minutes INTEGER, total_time_minutes INTEGER,
                flags_version INTEGER, rules_stamp TEXT, source_hash TEXT NOT NULL, written_at TEXT NOT NULL,
                techniques_json TEXT, title TEXT, nutrition_json TEXT, servings INTEGER,
                PRIMARY KEY (recipe_id, base, concerns))
            """);
        _connection.Execute("""
            INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                                         changes_json, verdict, cook_time_minutes, flags_version, source_hash, written_at, title)
            VALUES ('gratin', 'own:home', '',
                    '[{"raw":"200 ml Hafersahne","canonical_name":"hafersahne","role":"Supporting","replaces":0}]',
                    '["Mit Hafersahne backen."]', '[]', '[{"kind":"ingredient","where":0,"reason":"own"}]',
                    0, 50, 6, 'hash-then', 'w', 'Unser Gratin'),
                   ('gratin', 'own:home', '0=x', '[]', '[]', '[]', '[]', 2, NULL, 6, 'hash-then', 'w', 'Darauf angepasst')
            """);
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void List_ShowsOurTitleVerdictAndLines_ForTheHouseholdThatKeepsIt()
    {
        var home = new SqliteRecipeQuery(Cs, "home").Query(new RecipeFilter());

        var ours = Assert.Single(home, r => r.Id == "gratin");
        Assert.Equal("Unser Gratin", ours.Title);
        Assert.Equal(Verdict.Green, ours.Verdict);
        Assert.Equal(50, ours.TotalTimeMinutes);
        Assert.Contains("hafersahne", ours.CanonicalNames!);
        Assert.DoesNotContain("sahne", ours.CanonicalNames!);
        // Re-sorted by our verdict and title: both green, "Apfelkuchen" before "Unser Gratin".
        Assert.Equal(["apfel", "gratin"], home.Select(r => r.Id));
    }

    [Fact]
    public void List_OfAnotherHousehold_KeepsTheOriginal()
    {
        var other = new SqliteRecipeQuery(Cs, "family-2").Query(new RecipeFilter());

        var original = Assert.Single(other, r => r.Id == "gratin");
        Assert.Equal("Gratin", original.Title);
        Assert.Equal(Verdict.Yellow, original.Verdict);
        Assert.Contains("sahne", original.CanonicalNames!);
    }

    [Fact]
    public void List_ForAParty_EvaluatesOurVersionsFlags()
    {
        var forParty = new SqliteRecipeQuery(Cs, "home").Query(new RecipeFilter(Audience: [IntoleranceSettings.Default]));

        var ours = Assert.Single(forParty, r => r.Id == "gratin");
        Assert.Equal("Unser Gratin", ours.Title);
        Assert.Equal(Verdict.Green, ours.Verdict);
    }

    [Fact]
    public void List_FiltersOnOurVerdict()
    {
        var yellowOnly = new SqliteRecipeQuery(Cs, "home").Query(new RecipeFilter(OnlyVerdict: Verdict.Yellow));

        Assert.Empty(yellowOnly);
    }

    [Fact]
    public void RecipePage_SaysTheOriginalChanged_WhenTheHashesDiffer()
    {
        var detail = new OwnVersionRecipeQuery(new SqliteRecipeQuery(Cs, "home")).GetById("gratin");

        Assert.True(detail?.Own?.OriginalChanged);
    }

    [Fact]
    public void RecipePage_SaysNothing_WhileTheOriginalIsUnchanged()
    {
        _connection.Execute("UPDATE recipes SET source_hash = 'hash-then' WHERE id = 'gratin'");

        var detail = new OwnVersionRecipeQuery(new SqliteRecipeQuery(Cs, "home")).GetById("gratin");

        Assert.False(detail?.Own?.OriginalChanged);
    }

    [Fact]
    public void RecipePage_SaysNothing_ForAnOlderRowWithoutAHash()
    {
        _connection.Execute("UPDATE recipes SET source_hash = NULL WHERE id = 'gratin'");

        var detail = new OwnVersionRecipeQuery(new SqliteRecipeQuery(Cs, "home")).GetById("gratin");

        Assert.NotNull(detail?.Own);
        Assert.False(detail.Own.OriginalChanged);
    }
}
