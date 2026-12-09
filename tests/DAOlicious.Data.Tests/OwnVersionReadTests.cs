using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// A household's own version (wish 43b, docs/features/our-version.md): a row of recipe_variants with
/// base <c>own:&lt;household&gt;</c>, read only for that household and never picked as an adapted view.
/// </summary>
public sealed class OwnVersionReadTests : IDisposable
{
    private const string Cs = "Data Source=test_own_versions;Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _connection = new(Cs);

    public OwnVersionReadTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER,
                servings INTEGER, ingested_at TEXT NOT NULL)
            """);
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json,
                                 instructions_json, cook_time_minutes, flags_version, servings, ingested_at)
            VALUES ('gratin', 'Gratin', 'https://example.org/g', 1, 0,
                    '[{"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting"}]',
                    '[]', '["Mit Sahne backen."]', 40, 6, 4, 'x')
            """);
        _connection.Execute("CREATE TABLE recipe_households (recipe_id TEXT NOT NULL, household_id TEXT NOT NULL, added_at TEXT NOT NULL, PRIMARY KEY (recipe_id, household_id))");
        _connection.Execute("INSERT INTO recipe_households VALUES ('gratin', 'home', 'x'), ('gratin', 'family-2', 'x')");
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
        InsertOwn("home", "Unser Gratin", 2);
        InsertOwn("family-2", null, null);
        _connection.Execute("""
            INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                                         changes_json, verdict, source_hash, written_at)
            VALUES ('gratin', 'original', '0=Hafersahne', '[]', '[]', '[]', '[]', 0, 'hash', 'w')
            """);
    }

    public void Dispose() => _connection.Dispose();

    private void InsertOwn(string household, string? title, int? servings) => _connection.Execute("""
        INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                                     changes_json, verdict, cook_time_minutes, flags_version, source_hash, written_at,
                                     title, servings)
        VALUES ('gratin', @base, '',
                '[{"raw":"200 ml Hafersahne","canonical_name":"hafersahne","role":"Supporting","replaces":0},
                  {"raw":"Muskat","canonical_name":"muskat","role":"Supporting","replaces":-1}]',
                '["Mit Hafersahne backen."]', '[]',
                '[{"kind":"ingredient","where":0,"reason":"own"},{"kind":"removed_step","where":1,"reason":"own"}]',
                0, 50, 6, 'hash', 'w', @title, @servings)
        """, new { @base = StoredVariant.OwnBase(household), title, servings });

    [Fact]
    public void Variants_ReadTheOriginalsAndOnlyTheRequestHouseholdsOwnVersion()
    {
        var home = new SqliteRecipeQuery(Cs, "home").Variants("gratin");
        var other = new SqliteRecipeQuery(Cs, "family-2").Variants("gratin");
        var noHousehold = new SqliteRecipeQuery(Cs).Variants("gratin");

        Assert.Equal(["original", "own:home"], home.Select(v => v.Base).Order(StringComparer.Ordinal));
        Assert.Equal(["original", "own:family-2"], other.Select(v => v.Base).Order(StringComparer.Ordinal));
        Assert.Equal(["original", "own:home"], noHousehold.Select(v => v.Base).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void OwnVersion_CarriesItsTitleServingsAndChanges()
    {
        var own = Assert.Single(new SqliteRecipeQuery(Cs, "home").Variants("gratin"), v => v.IsOwnVersion);

        Assert.Equal("Unser Gratin", own.Title);
        Assert.Equal(2, own.Servings);
        Assert.Equal(["ingredient", "removed_step"], own.Changes.Select(c => c.Kind));
        Assert.Equal([0, -1], own.Ingredients.Select(l => l.Replaces));

        var query = new SqliteRecipeQuery(Cs, "home");
        var detail = own.On(query.GetById("gratin")!);
        Assert.Equal("Unser Gratin", detail.Title);
        Assert.Equal(2, detail.Servings);
        Assert.Equal(50, detail.CookTimeMinutes);
        Assert.Equal(Verdict.Green, detail.Verdict);
    }

    [Fact]
    public void OwnVersion_WithoutTitle_KeepsTheOriginalsTitleAndServings()
    {
        var query = new SqliteRecipeQuery(Cs, "family-2");
        var own = Assert.Single(query.Variants("gratin"), v => v.IsOwnVersion);

        var detail = own.On(query.GetById("gratin")!);

        Assert.Equal("Gratin", detail.Title);
        Assert.Equal(4, detail.Servings);
    }

    [Fact]
    public void OwnVersion_IsNeverPickedAsAnAdaptedView_ButWhatStandsOnItIs()
    {
        // An adapted view always resolves at least one swap; the own row's key is empty.
        var variants = new SqliteRecipeQuery(Cs, "home").Variants("gratin");

        Assert.All(variants.Where(v => v.IsOwnVersion), v => Assert.Equal(string.Empty, v.SwapKey));
        _connection.Execute("""
            INSERT INTO recipe_variants (recipe_id, base, concerns, ingredients_json, instructions_json, flags_json,
                                         changes_json, verdict, source_hash, written_at)
            VALUES ('gratin', 'own:home', '0=Hafersahne', '[]', '[]', '[]', '[]', 0, 'hash', 'w')
            """);
        var withOnTop = new SqliteRecipeQuery(Cs, "home").Variants("gratin");
        AdaptedRecipe adapted = new(
            [new AdaptedLine(0, [new AdaptedSegment("200 ml "), new AdaptedSegment("Sahne", "Hafersahne")], "Sahne")], [], []);

        var picked = WrittenVariants.Pick(withOnTop, adapted, v => v.Verdict);

        Assert.Equal(StoredVariant.OriginalBase, picked?.Base);
        Assert.Null(WrittenVariants.Pick(withOnTop.Where(v => v.Base != StoredVariant.OriginalBase), adapted, v => v.Verdict));
        Assert.Equal(("own:home", "0=Hafersahne"), WrittenVariants.Pick(withOnTop, adapted, v => v.Verdict, "own:home") is { } onOurs ? (onOurs.Base, onOurs.SwapKey) : default);
    }

    [Fact]
    public void LeavingARecipe_TakesTheHouseholdsOwnVersionAlong()
    {
        _ = new SqliteRecipeCommands(Cs, "family-2").Delete("gratin");

        Assert.Equal(1L, Count("SELECT COUNT(*) FROM recipe_variants WHERE base = 'own:home'"));
        Assert.Equal(0L, Count("SELECT COUNT(*) FROM recipe_variants WHERE base = 'own:family-2'"));
        Assert.Equal(1L, Count("SELECT COUNT(*) FROM recipes"));
    }

    [Fact]
    public void OwnVersionQuery_ShowsOurVersionAndStillReadsTheOriginal()
    {
        var query = new OwnVersionRecipeQuery(new SqliteRecipeQuery(Cs, "home"));

        var ours = query.GetById("gratin")!;
        var original = query.GetOriginal("gratin")!;

        Assert.Equal("Unser Gratin", ours.Title);
        Assert.Equal(["200 ml Hafersahne", "Muskat"], ours.Ingredients.Select(i => i.RawText));
        Assert.Equal(new OwnVersionNote(1, 1, "Gratin"), ours.Own);
        Assert.Equal("Gratin", original.Title);
        Assert.Null(original.Own);
        Assert.Equal(["200 ml Sahne"], original.Ingredients.Select(i => i.RawText));
    }

    [Fact]
    public void OwnVersionQuery_WithoutOurVersion_ReturnsTheOriginal()
    {
        _connection.Execute("INSERT INTO recipe_households VALUES ('gratin', 'family-3', 'x')");

        var detail = new OwnVersionRecipeQuery(new SqliteRecipeQuery(Cs, "family-3")).GetById("gratin")!;

        Assert.Equal("Gratin", detail.Title);
        Assert.Null(detail.Own);
    }

    [Fact]
    public void OwnVersionQuery_KeepsStepValuesOnlyWhileTheStepsStillFit()
    {
        var own = Assert.Single(new SqliteRecipeQuery(Cs, "home").Variants("gratin"), v => v.IsOwnVersion);
        var original = new SqliteRecipeQuery(Cs, "home").GetById("gratin")! with
        {
            Instructions = ["Sahne erhitzen.", "Backen."],
            StepMedia = [new StepMedia("https://example.org/1.jpg", null)],
            Nutrition = new StoredNutrition(1m, [], [], []),
        };

        var detail = OwnVersions.Apply(own, original);

        Assert.Null(detail.StepMedia);
        Assert.Null(detail.Techniques);
        // The original's values are keyed by its lines and flags: not shown for our text.
        Assert.Null(detail.Nutrition);
    }

    [Fact]
    public void DeleteOwnVersion_RemovesOnlyTheHouseholdsOwnRow()
    {
        Assert.True(new SqliteRecipeCommands(Cs, "home").DeleteOwnVersion("gratin"));
        Assert.False(new SqliteRecipeCommands(Cs, "home").DeleteOwnVersion("gratin"));

        Assert.Equal(0L, Count("SELECT COUNT(*) FROM recipe_variants WHERE base = 'own:home'"));
        Assert.Equal(1L, Count("SELECT COUNT(*) FROM recipe_variants WHERE base = 'own:family-2'"));
        Assert.Equal(1L, Count("SELECT COUNT(*) FROM recipe_variants WHERE base = 'original'"));
    }

    [Theory]
    [InlineData("web", true)]
    [InlineData("chefkoch", true)]
    [InlineData("social", true)]
    [InlineData(null, true)]
    [InlineData("photo", false)]
    [InlineData("text", false)]
    [InlineData("edited", false)]
    [InlineData("generated", false)]
    public void KeepsOriginal_OnlyForTextsFromElsewhere(string? origin, bool keeps) =>
        Assert.Equal(keeps, OwnVersions.KeepsOriginal(origin));

    private long Count(string sql)
    {
        using var cmd = _connection.CreateCommand();
#pragma warning disable CA2100 // fixed test SQL
        cmd.CommandText = sql;
#pragma warning restore CA2100
        return Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }
}
