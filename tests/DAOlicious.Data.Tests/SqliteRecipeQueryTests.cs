using System.Text.Json;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// TDD tests for SqliteRecipeQuery against a temporary in-memory SQLite DB.
/// Schema identical to write_db.py (iteration-1.md §6.1).
/// </summary>
public sealed partial class SqliteRecipeQueryTests : IDisposable
{
    /// <summary>Static mechanism array: cream (CA1861 — prefer static readonly over inline constant arrays).</summary>
    private static readonly string[] CreamMechanisms = ["HistamineLiberator"];

    /// <summary>Static mechanism array: tomato (CA1861 — prefer static readonly over inline constant arrays).</summary>
    private static readonly string[] TomatoMechanisms = ["HighHistamineContent", "HistamineLiberator"];

    /// <summary>Static instruction steps for green recipe (CA1861).</summary>
    private static readonly string[] GreenInstructionSteps =
        ["Hähnchen pochieren.", "Reis kochen.", "Zusammen servieren."];

    /// <summary>Shared in-memory connection (named so multiple connections can share it).</summary>
    private readonly SqliteConnection _connection;

    private readonly SqliteRecipeQuery _query;

    public SqliteRecipeQueryTests()
    {
        // Named in-memory DB — shared for the entire test class
        _connection = new SqliteConnection("Data Source=test_recipe_query;Mode=Memory;Cache=Shared");
        _connection.Open();
        SetupSchema(_connection);
        SeedTestData(_connection);

        _query = new SqliteRecipeQuery("Data Source=test_recipe_query;Mode=Memory;Cache=Shared");
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    // -----------------------------------------------------------------------
    // Schema + Seed
    // -----------------------------------------------------------------------

    private static void SetupSchema(SqliteConnection conn)
    {
        conn.Execute("""
            CREATE TABLE IF NOT EXISTS recipes (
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
        conn.Execute("""
            CREATE INDEX IF NOT EXISTS ix_recipes_verdict ON recipes(verdict)
        """);
    }

    private static void SeedTestData(SqliteConnection conn)
    {
        // ---- Green: poached chicken ----
        var greenIngredients = JsonSerializer.Serialize(new[]
        {
            new { raw = "400 g Hähnchenbrustfilet", canonical_name = "huhn", amount = (double?)400, unit = "g", role = "Defining" },
            new { raw = "200 g Jasminreis", canonical_name = "reis", amount = (double?)200, unit = "g", role = "Supporting" },
        });
        var greenInstructions = JsonSerializer.Serialize(GreenInstructionSteps);
        conn.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('green-1', 'Pochiertes Hähnchen mit Reis', 'https://example.com/haehnchen', 0, 0, @ing, '[]', @instr, '2026-06-10T10:00:00Z')
        """, new { ing = greenIngredients, instr = greenInstructions });

        // ---- Yellow: salmon pasta with cream (substitution available) ----
        var yellowIngredients = JsonSerializer.Serialize(new[]
        {
            new { raw = "300 g Lachs", canonical_name = "lachs", amount = (double?)300, unit = "g", role = "Defining" },
            new { raw = "200 ml Sahne", canonical_name = "sahne", amount = (double?)200, unit = "ml", role = "Supporting" },
            new { raw = "250 g Spaghetti", canonical_name = "spaghetti", amount = (double?)250, unit = "g", role = "Supporting" },
        });
        var yellowFlags = JsonSerializer.Serialize(new[]
        {
            new
            {
                display_name = "Sahne",
                canonical_name = "sahne",
                role = "Supporting",
                histamine_class = "Uncertain",
                mechanisms = CreamMechanisms,
                freshness_dependent = false,
                lactose = "High",
                suggested_substitution = new
                {
                    to_display = "Laktosefreie Sahne",
                    context = "Sauce",
                    quality = "Equivalent",
                    note = "Gleicher Geschmack, ohne Laktose",
                },
            },
        });
        // yellow-1 carries all four preparation times (rest > 0, so total != prep + cook) and an image.
        conn.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json,
                                 prep_time_minutes, cook_time_minutes, rest_time_minutes, total_time_minutes, image_path, ingested_at)
            VALUES ('yellow-1', 'Lachspasta mit Sahne', 'https://example.com/lachspasta', 1, 0, @ing, @flags, '[]',
                    20, 15, 480, 515, '/recipe-images/yellow-1.jpg', '2026-06-10T10:00:00Z')
        """, new { ing = yellowIngredients, flags = yellowFlags });

        // ---- Red: Shakshuka with tomato ----
        var redIngredients = JsonSerializer.Serialize(new[]
        {
            new { raw = "4 Tomaten", canonical_name = "tomate", amount = (double?)4, unit = (string?)null, role = "Defining" },
            new { raw = "3 Eier", canonical_name = "ei", amount = (double?)3, unit = (string?)null, role = "Supporting" },
            new { raw = "1 Zwiebel", canonical_name = "zwiebel", amount = (double?)1, unit = (string?)null, role = "Supporting" },
        });
        var redFlags = JsonSerializer.Serialize(new[]
        {
            new
            {
                display_name = "Tomate",
                role = "Defining",
                histamine_class = "Avoid",
                mechanisms = TomatoMechanisms,
                freshness_dependent = false,
                lactose = "None",
                suggested_substitution = (object?)null,
            },
        });
        conn.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('red-1', 'Shakshuka', 'https://example.com/shakshuka', 2, 1, @ing, @flags, '[]', '2026-06-10T10:00:00Z')
        """, new { ing = redIngredients, flags = redFlags });
    }

    // -----------------------------------------------------------------------
    // Tests
    // -----------------------------------------------------------------------

    // -----------------------------------------------------------------------
    // Per-person evaluation (BRIEF §5) — flags evaluated at runtime, no scoring
    // -----------------------------------------------------------------------

    private static readonly IntoleranceSettings[] LactoseOnly = [new(false, true, true)];
    private static readonly IntoleranceSettings[] HistamineOnly = [new(true, false, true)];

    [Fact]
    public void Query_ListItems_CarryTimeIngredientAndCanonicalNames_ForSearchFilterAndTastes()
    {
        foreach (var filter in new[] { new RecipeFilter(HideRed: false), new RecipeFilter(HideRed: false, Audience: LactoseOnly) })
        {
            var results = _query.Query(filter);

            var pasta = Assert.Single(results, r => r.Id == "yellow-1");
            Assert.Equal(515, pasta.TotalTimeMinutes);
            Assert.Equal(["lachs", "sahne", "spaghetti"], pasta.Ingredients);
            Assert.Equal(["lachs", "sahne", "spaghetti"], pasta.CanonicalNames);
            Assert.Equal(["lachs"], pasta.MainIngredients);
            Assert.Equal(["tomate"], Assert.Single(results, r => r.Id == "red-1").MainIngredients);
            Assert.Null(Assert.Single(results, r => r.Id == "red-1").TotalTimeMinutes);
        }
    }

    [Fact]
    public void Query_WithoutTagColumns_GivesNoTagsAndLastIngestTime()
    {
        var pasta = Assert.Single(_query.Query(new RecipeFilter(HideRed: false)), r => r.Id == "yellow-1");

        Assert.Empty(pasta.Tags ?? []);
        Assert.Equal("2026-06-10T10:00:00Z", pasta.AddedAt);
        Assert.Empty(_query.GetById("yellow-1")!.Tags ?? []);
    }

    [Fact]
    public void Query_WithTagColumns_CarriesTagsAndFirstIngestTime()
    {
        _connection.Execute("ALTER TABLE recipes ADD COLUMN tags_json TEXT");
        _connection.Execute("ALTER TABLE recipes ADD COLUMN first_ingested_at TEXT");
        _connection.Execute("""
            UPDATE recipes SET tags_json = '["hauptgericht"]', first_ingested_at = '2026-01-01T00:00:00Z'
            WHERE id = 'yellow-1'
            """);

        foreach (var filter in new[] { new RecipeFilter(HideRed: false), new RecipeFilter(HideRed: false, Audience: LactoseOnly) })
        {
            var results = _query.Query(filter);
            var pasta = Assert.Single(results, r => r.Id == "yellow-1");
            Assert.Equal(["hauptgericht"], pasta.Tags);
            Assert.Equal("2026-01-01T00:00:00Z", pasta.AddedAt);
            Assert.Equal("2026-06-10T10:00:00Z", Assert.Single(results, r => r.Id == "red-1").AddedAt);
        }

        Assert.Equal(["hauptgericht"], _query.GetById("yellow-1")!.Tags);
    }

    [Fact]
    public void Query_WithAudience_OwnExperience_RatesUnflaggedLinesByTheirRole()
    {
        // Chicken is fine on every list; this person reacts to it anyway (defining → red),
        // and to rice (supporting → yellow, leave it out).
        var reactsToChicken = new IntoleranceSettings(false, true, true) { NotTolerated = ["Huhn"] };
        var reactsToRice = new IntoleranceSettings(false, true, true) { NotTolerated = ["Reis"] };

        Assert.DoesNotContain(_query.Query(new RecipeFilter(HideRed: true, Audience: [reactsToChicken])), r => r.Id == "green-1");
        var rice = Assert.Single(_query.Query(new RecipeFilter(HideRed: true, Audience: [reactsToRice])), r => r.Id == "green-1");
        Assert.Equal(Verdict.Yellow, rice.Verdict);
        Assert.Equal(["Reis"], rice.FlagSummary);
        Assert.Equal(Verdict.Red, _query.GetById("green-1")!.EvaluatedFor([reactsToChicken]).Verdict);
    }

    [Fact]
    public void Query_WithAudience_LactoseOnlyPerson_SeesShakshukaGreen()
    {
        var results = _query.Query(new RecipeFilter(HideRed: true, Audience: LactoseOnly));

        var shakshuka = Assert.Single(results, r => r.Id == "red-1");
        Assert.Equal(Verdict.Green, shakshuka.Verdict);
        Assert.False(shakshuka.HasUnfixableCore);
        Assert.Empty(shakshuka.FlagSummary);

        var pasta = Assert.Single(results, r => r.Id == "yellow-1");
        Assert.Equal(Verdict.Yellow, pasta.Verdict);
        Assert.Equal(["Sahne"], pasta.FlagSummary);
        Assert.Equal([new LineSwap("sahne", "Laktosefreie Sahne")], pasta.Swaps);
        Assert.Null(shakshuka.Swaps);
    }

    [Fact]
    public void Query_WithAudience_HidesRedForThatPerson_AndSortsByVerdict()
    {
        var results = _query.Query(new RecipeFilter(HideRed: true, Audience: HistamineOnly));

        Assert.DoesNotContain(results, r => r.Id == "red-1");
        Assert.Equal(results.OrderBy(r => r.Verdict).Select(r => r.Id), results.Select(r => r.Id));
    }

    [Fact]
    public void Query_WithGroupAudience_UsesStrictestVerdict()
    {
        IntoleranceSettings[] both = [.. LactoseOnly, .. HistamineOnly];
        var results = _query.Query(new RecipeFilter(HideRed: false, Audience: both));

        Assert.Equal(Verdict.Red, Assert.Single(results, r => r.Id == "red-1").Verdict);
    }

    [Fact]
    public void GetById_EvaluatedFor_FiltersFlagsForPerson()
    {
        var stored = _query.GetById("red-1");
        Assert.NotNull(stored);

        var forLactose = stored.EvaluatedFor(LactoseOnly);
        Assert.Equal(Verdict.Green, forLactose.Verdict);
        Assert.Empty(forLactose.Flags);

        var forHistamine = stored.EvaluatedFor(HistamineOnly);
        Assert.Equal(Verdict.Red, forHistamine.Verdict);
        Assert.True(forHistamine.HasUnfixableCore);
        Assert.Equal("Tomate", Assert.Single(forHistamine.Flags).DisplayName);
    }

    /// <summary>A flags_json v4 row as the ingest writes it (ADR 0007), trimmed to the essentials.</summary>
    private const string MilkFlagsV3 = """
        [ { "display_name": "Milch", "role": "defining", "histamine_class": "WellTolerated", "mechanisms": [],
            "freshness_dependent": false, "lactose": "High", "contains": ["Milk"], "may_contain": [],
            "suggested_substitution": { "to_display": "Laktosefreie Milch", "context": "Any", "quality": "Equivalent", "note": "" },
            "alternatives": [
              { "to_display": "Laktosefreie Milch", "context": "Any", "quality": "Equivalent", "note": "",
                "remaining": { "histamine_class": "WellTolerated", "freshness_dependent": false, "lactose": "None", "contains": ["Milk"], "may_contain": [] } },
              { "to_display": "Haferdrink", "context": "Any", "quality": "Acceptable", "note": "",
                "remaining": { "histamine_class": "WellTolerated", "freshness_dependent": false, "lactose": "None", "contains": ["Gluten"], "may_contain": [] } },
              { "to_display": "Sojadrink", "context": "Any", "quality": "Acceptable", "note": "",
                "remaining": { "histamine_class": "WellTolerated", "freshness_dependent": false, "lactose": "None", "contains": ["Soy"], "may_contain": [] } } ] } ]
        """;

    [Fact]
    public void FlagsV3_EvaluatedPerAudience_PicksSubstitutionThatFitsEveryone()
    {
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('milk-1', 'Milchsuppe', 'https://example.org/m', 0, 0, '[]', '{MilkFlagsV3.Replace("'", "''", StringComparison.Ordinal)}', '[]', '2026-12-07')
            """);
        var stored = _query.GetById("milk-1")!;
        var vegan = new IntoleranceSettings(false, false, true, Diet: Diet.Vegan);
        var celiac = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Gluten);

        var forLactose = stored.EvaluatedFor(LactoseOnly);
        var forVeganCeliac = stored.EvaluatedFor([vegan, celiac]);
        var forHistamine = stored.EvaluatedFor(HistamineOnly);

        Assert.Equal("Laktosefreie Milch", Assert.Single(forLactose.Flags).SuggestedSubstitution?.ToDisplay);
        Assert.Equal(Verdict.Yellow, forVeganCeliac.Verdict);
        Assert.Equal("Sojadrink", Assert.Single(forVeganCeliac.Flags).SuggestedSubstitution?.ToDisplay);
        Assert.Empty(forHistamine.Flags);
        Assert.Equal(["Milk"], stored.Flags[0].Contains);
    }

    [Fact]
    public void ListItems_CarryContainedTraits_OnlyForCurrentFlags()
    {
        _connection.Execute("ALTER TABLE recipes ADD COLUMN flags_version INTEGER");
        _connection.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, instructions_json, ingested_at, flags_version)
            VALUES ('milk-1', 'Milchsuppe', 'https://example.org/m', 0, 0, '[]', '{MilkFlagsV3.Replace("'", "''", StringComparison.Ordinal)}', '[]', '2026-12-07', {RecipeDbSchema.FlagsVersion})
            """);

        foreach (var items in new[] { _query.Query(new RecipeFilter(HideRed: false)), _query.Query(new RecipeFilter(HideRed: false, Audience: HistamineOnly)) })
        {
            Assert.Equal(FoodTraits.Milk, Assert.Single(items, r => r.Id == "milk-1").Traits);
            Assert.Null(Assert.Single(items, r => r.Id == "yellow-1").Traits);
        }
    }

    [Fact]
    public void NeedsFullFlags_ForDietsAndAllergies()
    {
        Assert.False(RecipeEvaluation.NeedsFullFlags(LactoseOnly));
        Assert.True(RecipeEvaluation.NeedsFullFlags([new IntoleranceSettings(false, false, true, Diet: Diet.Vegetarian)]));
        Assert.True(RecipeEvaluation.NeedsFullFlags([new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Gluten)]));
    }

    [Fact]
    public void Translation_WithoutTranslationTable_FallsBackToGerman()
    {
        // Older DBs have no recipe_translations table yet (created by the next import).
        var english = new ContentLanguage(["en"]);

        var detail = _query.GetById("yellow-1", english);
        var list = _query.Query(new RecipeFilter(Language: english));

        Assert.Equal("Lachspasta mit Sahne", detail!.Title);
        Assert.False(detail.IsTranslated);
        Assert.Contains(list, r => r.Title == "Lachspasta mit Sahne");
    }

    [Fact]
    public void GetById_ReadsCanonicalNameOfFlag_AndToleratesItsAbsence()
    {
        Assert.Equal("sahne", Assert.Single(_query.GetById("yellow-1")!.Flags).CanonicalName);
        Assert.All(_query.GetById("red-1")!.Flags, f => Assert.Null(f.CanonicalName));
    }

    [Fact]
    public void RowsWithoutFlagsVersionColumn_AreMarkedLegacy()
    {
        Assert.All(_query.Query(new RecipeFilter(HideRed: false)), r => Assert.True(r.HasLegacyFlags));
        Assert.True(_query.GetById("red-1")!.HasLegacyFlags);
    }

    [Fact]
    public void RowsWithCurrentFlagsVersion_AreNotLegacy()
    {
        _connection.Execute("ALTER TABLE recipes ADD COLUMN flags_version INTEGER");
        _connection.Execute($"UPDATE recipes SET flags_version = {RecipeDbSchema.FlagsVersion} WHERE id = 'red-1'");
        _connection.Execute("UPDATE recipes SET flags_version = 3 WHERE id = 'yellow-1'");

        var items = _query.Query(new RecipeFilter(HideRed: false, Audience: HistamineOnly));
        Assert.False(Assert.Single(items, r => r.Id == "red-1").HasLegacyFlags);
        Assert.True(Assert.Single(items, r => r.Id == "yellow-1").HasLegacyFlags);
        Assert.False(_query.GetById("red-1")!.HasLegacyFlags);
    }

    [Fact]
    public void NeedsFullFlags_OnlyForStricterThanDefault()
    {
        Assert.False(RecipeEvaluation.NeedsFullFlags([IntoleranceSettings.Default]));
        Assert.True(RecipeEvaluation.NeedsFullFlags([IntoleranceSettings.Default with { AssumeFresh = false }]));
        Assert.True(RecipeEvaluation.NeedsFullFlags([IntoleranceSettings.Default with { AvoidLowLactose = true }]));
    }

    [Fact]
    public void Query_HideRedTrue_ReturnsOnlyGreenAndYellow()
    {
        var filter = new RecipeFilter(HideRed: true);
        var results = _query.Query(filter);

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.NotEqual(Verdict.Red, r.Verdict));
        Assert.Contains(results, r => r.Verdict == Verdict.Green);
        Assert.Contains(results, r => r.Verdict == Verdict.Yellow);
    }

    [Fact]
    public void Query_HideRedFalse_ReturnsAllThree()
    {
        var filter = new RecipeFilter(HideRed: false);
        var results = _query.Query(filter);

        Assert.Equal(3, results.Count);
        Assert.Contains(results, r => r.Verdict == Verdict.Green);
        Assert.Contains(results, r => r.Verdict == Verdict.Yellow);
        Assert.Contains(results, r => r.Verdict == Verdict.Red);
    }

    [Fact]
    public void Query_OnlyVerdict_Yellow_ReturnsOnlyYellow()
    {
        var filter = new RecipeFilter(HideRed: false, OnlyVerdict: Verdict.Yellow);
        var results = _query.Query(filter);

        _ = Assert.Single(results);
        Assert.Equal(Verdict.Yellow, results[0].Verdict);
        Assert.Equal("yellow-1", results[0].Id);
    }

    [Fact]
    public void Query_OnlyWithoutUnfixableCore_ExcludesRed()
    {
        var filter = new RecipeFilter(HideRed: false, OnlyWithoutUnfixableCore: true);
        var results = _query.Query(filter);

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.False(r.HasUnfixableCore));
    }

    [Fact]
    public void GetById_ExistingId_ReturnsDetailWithFlags()
    {
        var detail = _query.GetById("yellow-1");

        Assert.NotNull(detail);
        Assert.Equal("yellow-1", detail.Id);
        Assert.Equal("Lachspasta mit Sahne", detail.Title);
        Assert.Equal(Verdict.Yellow, detail.Verdict);
        Assert.False(detail.HasUnfixableCore);

        // Flags deserialised
        _ = Assert.Single(detail.Flags);
        var flag = detail.Flags[0];
        Assert.Equal("Sahne", flag.DisplayName);
        Assert.Equal("Supporting", flag.Role);
        Assert.Equal("Uncertain", flag.HistamineClass);
        Assert.Contains("HistamineLiberator", flag.Mechanisms);
        Assert.False(flag.FreshnessDependent);
        Assert.Equal("High", flag.Lactose);

        // Substitution deserialised
        Assert.NotNull(flag.SuggestedSubstitution);
        Assert.Equal("Laktosefreie Sahne", flag.SuggestedSubstitution.ToDisplay);
        Assert.Equal("Equivalent", flag.SuggestedSubstitution.Quality);
    }

    [Fact]
    public void GetById_RedRecipe_HasNullSubstitution()
    {
        var detail = _query.GetById("red-1");

        Assert.NotNull(detail);
        Assert.Equal(Verdict.Red, detail.Verdict);
        Assert.True(detail.HasUnfixableCore);

        var flag = Assert.Single(detail.Flags);
        Assert.Equal("Tomate", flag.DisplayName);
        Assert.Equal("Avoid", flag.HistamineClass);
        Assert.Null(flag.SuggestedSubstitution);
    }

    [Fact]
    public void GetById_UnknownId_ReturnsNull()
    {
        var detail = _query.GetById("does-not-exist");
        Assert.Null(detail);
    }

    [Fact]
    public void GetById_GreenRecipe_HasEmptyFlags()
    {
        var detail = _query.GetById("green-1");

        Assert.NotNull(detail);
        Assert.Equal(Verdict.Green, detail.Verdict);
        Assert.Empty(detail.Flags);
        Assert.Equal(2, detail.Ingredients.Count);
    }

    [Fact]
    public void Query_ListItems_HaveFlagSummary()
    {
        var filter = new RecipeFilter(HideRed: false);
        var results = _query.Query(filter);

        var yellow = results.First(r => r.Id == "yellow-1");
        Assert.NotEmpty(yellow.FlagSummary);
        Assert.Contains(yellow.FlagSummary, s => s.Contains("Sahne", StringComparison.Ordinal));

        var green = results.First(r => r.Id == "green-1");
        Assert.Empty(green.FlagSummary);
    }

    [Fact]
    public void GetById_GreenRecipe_HasInstructions()
    {
        var detail = _query.GetById("green-1");

        Assert.NotNull(detail);
        Assert.Equal(3, detail.Instructions.Count);
        Assert.Equal("Hähnchen pochieren.", detail.Instructions[0]);
        Assert.Equal("Zusammen servieren.", detail.Instructions[2]);
    }

    [Fact]
    public void GetById_YellowRecipe_EmptyInstructions_ReturnsEmptyList()
    {
        // yellow-1 was seeded with instructions_json = '[]'
        var detail = _query.GetById("yellow-1");

        Assert.NotNull(detail);
        Assert.Empty(detail.Instructions);
    }

    [Fact]
    public void GetById_YellowRecipe_HasAllPreparationTimes()
    {
        var detail = _query.GetById("yellow-1");

        Assert.NotNull(detail);
        Assert.Equal(20, detail.PrepTimeMinutes);
        Assert.Equal(15, detail.CookTimeMinutes);
        Assert.Equal(480, detail.RestTimeMinutes);
        // Total includes the resting time: 20 + 15 + 480 = 515 (the whole point of the feature).
        Assert.Equal(515, detail.TotalTimeMinutes);
    }

    [Fact]
    public void GetById_RecipeWithoutTimes_HasNullPreparationTimes()
    {
        // green-1 was seeded without any time columns -> all NULL.
        var detail = _query.GetById("green-1");

        Assert.NotNull(detail);
        Assert.Null(detail.PrepTimeMinutes);
        Assert.Null(detail.CookTimeMinutes);
        Assert.Null(detail.RestTimeMinutes);
        Assert.Null(detail.TotalTimeMinutes);
    }

    [Fact]
    public void GetById_ReadsServings_AndOlderDatabasesWithoutTheColumn()
    {
        // The seeded schema predates the column: an old DB on the volume still loads.
        Assert.Null(_query.GetById("yellow-1")!.Servings);

        _connection.Execute("ALTER TABLE recipes ADD COLUMN servings INTEGER");
        _connection.Execute("UPDATE recipes SET servings = 4 WHERE id = 'yellow-1'");

        Assert.Equal(4, _query.GetById("yellow-1")!.Servings);
        Assert.Null(_query.GetById("green-1")!.Servings);
    }

    [Fact]
    public void GetById_YellowRecipe_HasImagePath()
    {
        var detail = _query.GetById("yellow-1");

        Assert.NotNull(detail);
        Assert.Equal("/recipe-images/yellow-1.jpg", detail.ImagePath);
    }

    [Fact]
    public void Query_ListItems_CarryImagePath_OnBothPaths()
    {
        var plain = _query.Query(new RecipeFilter(HideRed: false));
        var perPerson = _query.Query(new RecipeFilter(HideRed: false, Audience: [IntoleranceSettings.Default]));

        foreach (var results in new[] { plain, perPerson })
        {
            Assert.Equal("/recipe-images/yellow-1.jpg", results.First(r => r.Id == "yellow-1").ImagePath);
            Assert.Null(results.First(r => r.Id == "green-1").ImagePath);
        }
    }

    [Fact]
    public void GetById_RecipeWithoutImage_HasNullImagePath()
    {
        // green-1 was seeded without an image_path -> NULL.
        var detail = _query.GetById("green-1");

        Assert.NotNull(detail);
        Assert.Null(detail.ImagePath);
    }

    [Fact]
    public void GetById_EmptyInstructionsJson_ReturnsEmptyList()
    {
        // Insert a recipe row with an empty-string instructions_json to verify graceful handling.
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core,
                                 ingredients_json, flags_json, instructions_json, ingested_at)
            VALUES ('empty-instr', 'EmptyTest', 'manual', 0, 0, '[]', '[]', '', '2026-01-01')
            """);

        var detail = _query.GetById("empty-instr");

        Assert.NotNull(detail);
        Assert.Empty(detail.Instructions);
    }
}

/// <summary>
/// Helper extension — executes SQL without a parameter-mapping framework.
/// </summary>
internal static class SqliteConnectionExtensions
{
    internal static void Execute(this SqliteConnection conn, string sql, object? parameters = null)
    {
        using var cmd = conn.CreateCommand();
        // sql comes from our own test fixtures, never from user input
#pragma warning disable CA2100
        cmd.CommandText = sql;
#pragma warning restore CA2100
        if (parameters != null)
        {
            foreach (var prop in parameters.GetType().GetProperties())
            {
                var param = cmd.CreateParameter();
                param.ParameterName = "@" + prop.Name;
                param.Value = prop.GetValue(parameters) ?? DBNull.Value;
                _ = cmd.Parameters.Add(param);
            }
        }

        _ = cmd.ExecuteNonQuery();
    }
}
