using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The recipes.db contract (<c>data/recipes-db-contract.json</c>) seen from the read side.
/// The ingest checks the same file (<c>ingest/tests/test_db_contract.py</c>), so a column or
/// version changed on one side only fails one of the two suites.
/// </summary>
public sealed class RecipeDbContractTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-contract-").FullName;
    private string Db => Path.Combine(_dir, "recipes.db");

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void KnownVersions_MatchTheContract()
    {
        using var contract = Contract();
        Assert.Equal(RecipeDbSchema.KnownVersion, contract.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(RecipeDbSchema.FlagsVersion, contract.RootElement.GetProperty("flagsVersion").GetInt32());
    }

    [Fact]
    public void ReadSide_ReadsADatabaseBuiltFromTheContract()
    {
        using var contract = Contract();
        CreateFromContract(contract);

        var query = new SqliteRecipeQuery($"Data Source={Db};Pooling=False");
        var row = Assert.Single(query.Query(new RecipeFilter(HideRed: false)));
        Assert.Equal("Gratin", row.Title);
        var detail = query.GetById("a");
        Assert.Equal("Gratin", detail?.Title);
        Assert.False(detail?.HasLegacyFlags);
        Assert.Equal(RecipeDbSchema.KnownVersion, RecipeDbSchema.ReadVersion(Db));
    }

    [Fact]
    public void ReadSide_ReadsATranslationFromTheContractColumns()
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO recipe_translations (recipe_id, lang, title, ingredients_json, instructions_json, source_hash)
                VALUES ('a', 'en', 'Gratin (English)', '[]', '["Bake."]', 'h')
                """);
        }

        var query = new SqliteRecipeQuery($"Data Source={Db};Pooling=False");
        var detail = query.GetById("a", new ContentLanguage(["en"]));
        Assert.True(detail?.IsTranslated);
        Assert.Equal("Gratin (English)", detail?.Title);
        Assert.Equal(["Bake."], detail?.Instructions);
    }

    [Theory]
    [InlineData("#a0b1c2", "#a0b1c2")]
    [InlineData("red; background: url(x)", null)]
    [InlineData(null, null)]
    public void ReadSide_ReadsThePhotoTone_OnlyAsAPlainHexColour(string? stored, string? expected)
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("UPDATE recipes SET image_path = '/recipe-images/a.jpg'");
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO recipe_image_tones (image_path, tone) VALUES ('/recipe-images/a.jpg', @tone)";
            _ = cmd.Parameters.AddWithValue("@tone", (object?)stored ?? DBNull.Value);
            _ = cmd.ExecuteNonQuery();
        }

        var query = new SqliteRecipeQuery($"Data Source={Db};Pooling=False");
        Assert.Equal(expected, query.GetById("a")?.ImageTone);
        // The list's photo shelves read the same values, filtered the same way.
        Assert.Equal(expected, query.ImageTones().GetValueOrDefault("/recipe-images/a.jpg"));

        // A file from before schema 15 has no tone table: the photo shows on the neutral surface.
        using (var conn = Open())
        {
            conn.Execute("DROP TABLE recipe_image_tones");
        }

        Assert.Null(query.GetById("a")?.ImageTone);
        Assert.Empty(query.ImageTones());
        Assert.Equal("/recipe-images/a.jpg", query.GetById("a")?.ImagePath);
    }

    [Fact]
    public void ReadVersion_IsZeroForAFileFromBeforeTheVersion()
    {
        using (var conn = Open())
        {
            conn.Execute("CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL)");
        }

        Assert.Equal(0, RecipeDbSchema.ReadVersion(Db));
    }

    [Fact]
    public void ReadVersion_IsNullWithoutAReadableFile()
    {
        Assert.Null(RecipeDbSchema.ReadVersion(Db));

        File.WriteAllText(Db, "not a database");
        Assert.Null(RecipeDbSchema.ReadVersion(Db));
    }

    [Fact]
    public void ReadSide_ReadsAProductFromTheContractColumns()
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO products (barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                    traces_json, coverage, lactose_free, flags_version, rules_stamp, source_modified, fetched_at)
                VALUES ('7610000000001', 'Joghurt', 'Hof', '180 g', 'ok',
                    '[{"raw": "Milch", "canonical_name": "milch", "percent": null, "nested": false}, {"raw": "Kulturen", "canonical_name": "kulturen", "percent": null, "nested": false}]',
                    '[{"display_name": "Milch", "role": "Defining", "histamine_class": "WellTolerated", "lactose": "High", "contains": ["Milk"], "canonical_name": "milch"}]',
                    '["kulturen"]', '["TreeNuts"]', 0.5, 0, 4, 's', '2026-11-30T08:00:00+00:00', '2026-12-08T07:00:00+00:00')
                """);
        }

        var products = new SqliteProductQuery($"Data Source={Db};Pooling=False");
        var product = products.Find("7610000000001");

        Assert.NotNull(product);
        Assert.Equal(DAOlicious.Domain.ProductState.Ok, product.State);
        Assert.Equal(["Milch", "Kulturen"], product.Lines.Select(l => l.Raw));
        Assert.Equal("Milch", Assert.Single(product.Flags).DisplayName);
        Assert.Equal(["kulturen"], product.Unknown);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero), product.DataDate);
        Assert.Null(products.Find("4000000000000"));

        var lactose = new DAOlicious.Domain.IntoleranceSettings(false, true, true);
        var (answer, reasons) = ProductEvaluation.Evaluate(product, [lactose]);
        Assert.Equal(DAOlicious.Domain.Verdict.Red, answer.Verdict);
        Assert.Equal("Milch", Assert.Single(reasons).DisplayName);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void ReadSide_ProductFromBeforeTheRyeTrait_IsNotFineForRye(int flagsVersion, bool mayBeRye)
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute($$"""
                INSERT INTO products (barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                    traces_json, coverage, lactose_free, flags_version, rules_stamp, source_modified, fetched_at)
                VALUES ('7610000000002', 'Flocken', 'Hof', '500 g', 'ok',
                    '[{"raw": "Haferflocken", "canonical_name": "haferflocken", "percent": null, "nested": false}]',
                    '[{"display_name": "Haferflocken", "role": "Defining", "histamine_class": "WellTolerated", "lactose": "None", "contains": ["Gluten"], "canonical_name": "haferflocken"}]',
                    '[]', '[]', 1, 0, {{flagsVersion}}, 's', '2026-11-30T08:00:00+00:00', '2026-12-08T07:00:00+00:00')
                """);
        }

        var product = new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("7610000000002");

        Assert.NotNull(product);
        var rye = new DAOlicious.Domain.IntoleranceSettings(false, false, true, Avoid: DAOlicious.Domain.FoodTraits.Rye);
        var expected = mayBeRye ? DAOlicious.Domain.Verdict.Red : DAOlicious.Domain.Verdict.Green;
        Assert.Equal(expected, ProductEvaluation.Evaluate(product, [rye]).Answer.Verdict);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void ReadSide_WheatFromBeforeTheRyeTrait_LeavesRyeOpen(int flagsVersion, bool mayBeRye)
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute($$"""
                INSERT INTO products (barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                    traces_json, coverage, lactose_free, flags_version, rules_stamp, source_modified, fetched_at)
                VALUES ('7610000000003', 'Backmischung', 'Hof', '500 g', 'ok',
                    '[{"raw": "Weizen-Roggenmehl", "canonical_name": "weizen-roggenmehl", "percent": null, "nested": false}]',
                    '[{"display_name": "Weizen-Roggenmehl", "role": "Defining", "histamine_class": "WellTolerated", "lactose": "None", "contains": ["Gluten", "Wheat"], "canonical_name": "weizen-roggenmehl"}]',
                    '[]', '["Gluten", "Wheat"]', 1, 0, {{flagsVersion}}, 's', '2026-11-30T08:00:00+00:00', '2026-12-08T07:00:00+00:00')
                """);
        }

        var product = new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("7610000000003");

        Assert.NotNull(product);
        var rye = new DAOlicious.Domain.IntoleranceSettings(false, false, true, Avoid: DAOlicious.Domain.FoodTraits.Rye);
        var answer = ProductEvaluation.Evaluate(product, [rye]).Answer;
        Assert.Equal(mayBeRye ? DAOlicious.Domain.Verdict.Red : DAOlicious.Domain.Verdict.Green, answer.Verdict);
        Assert.Equal(mayBeRye, answer.GlutenMayBeRye);
    }

    [Fact]
    public void ReadSide_ProductDoses_MakeItYellow_WithTheSmallLineAsReason()
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO products (barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                    traces_json, coverage, lactose_free, flags_version, rules_stamp, source_modified, fetched_at)
                VALUES ('2000000000046', 'Riegel', '', '', 'ok',
                    '[{"raw": "Reis", "canonical_name": "reis", "percent": 70, "nested": false}, {"raw": "Honig", "canonical_name": "honig", "percent": 2, "nested": false}]',
                    '[{"display_name": "Honig", "role": "Defining", "histamine_class": "WellTolerated", "lactose": "None", "contains": ["Honey", "Fructose"], "canonical_name": "honig", "doses": {"Fructose": "small"}}]',
                    '[]', '[]', 1, 0, 5, 's', '2026-11-30T08:00:00+00:00', '2026-12-08T07:00:00+00:00')
                """);
        }

        var product = new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("2000000000046");
        Assert.NotNull(product);

        var avoider = new DAOlicious.Domain.IntoleranceSettings(false, false, true) { Avoid = DAOlicious.Domain.FoodTraits.Fructose };
        var small = avoider with { SmallAmountsFine = DAOlicious.Domain.FoodTraits.Fructose };
        var (answer, reasons) = ProductEvaluation.Evaluate(product, [small]);
        Assert.Equal(DAOlicious.Domain.Verdict.Yellow, answer.Verdict);
        Assert.Equal("Honig", Assert.Single(reasons).DisplayName);
        Assert.Equal(DAOlicious.Domain.Verdict.Red, ProductEvaluation.Evaluate(product, [avoider]).Answer.Verdict);
    }

    [Theory]
    [InlineData("no-ingredients", "home", true)]
    [InlineData("other-language", "home", true)]
    [InlineData("ok", "home", false)]
    [InlineData("no-ingredients", "BBBBBBBBBBBBBBBBBBBBBBBBBB", false)]
    public void ProductQuery_ShowsOnlyTheOwnLabel_AndNeverOverAGermanList(string offState, string household, bool fromLabel)
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute($"""
                INSERT INTO products (barcode, name, brand, quantity, state, lines_json, flags_json, unknown_json,
                    traces_json, coverage, lactose_free, flags_version, rules_stamp, source_modified, fetched_at)
                VALUES ('7610000000001', 'OFF', '', '', '{offState}', '[]', '[]', '[]', '[]', 1, 0, 7, 's',
                    '2026-11-30T08:00:00+00:00', '2026-12-01T07:00:00+00:00');
                INSERT INTO product_labels (household_id, barcode, name, brand, quantity, state, lines_json, flags_json,
                    unknown_json, traces_json, coverage, lactose_free, flags_version, rules_stamp, saved_at)
                VALUES ('home', '7610000000001', 'Label', '', '', 'ok', '[]', '[]', '[]', '[]', 1, 0, 7, 's',
                    '2026-12-09T07:00:00+00:00');
                """);
        }

        var product = new SqliteProductQuery($"Data Source={Db};Pooling=False", household).Find("7610000000001");

        Assert.Equal(fromLabel, product?.FromLabel);
        Assert.Equal(fromLabel ? "Label" : "OFF", product?.Name);
        if (fromLabel)
        {
            Assert.Equal(new DateTimeOffset(2026, 12, 9, 7, 0, 0, TimeSpan.Zero), product?.DataDate);
        }
    }

    [Fact]
    public void ProductQuery_FindsALabel_WithoutAnOpenFoodFactsRow_AndWithoutTheTable()
    {
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO product_labels (household_id, barcode, name, brand, quantity, state, lines_json, flags_json,
                    unknown_json, traces_json, coverage, lactose_free, flags_version, rules_stamp, saved_at)
                VALUES ('home', '7610000000001', 'Label', '', '', 'ok', '[]', '[]', '[]', '[]', 1, 0, 7, 's',
                    '2026-12-09T07:00:00+00:00');
                """);
        }

        Assert.True(new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("7610000000001")?.FromLabel);
        Assert.Null(new SqliteProductQuery($"Data Source={Db};Pooling=False", "CCCCCCCCCCCCCCCCCCCCCCCCCC").Find("7610000000001"));

        // A file from before schema 13 has no label table: only Open Food Facts answers.
        using (var conn = Open())
        {
            conn.Execute("DROP TABLE product_labels");
        }

        Assert.Null(new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("7610000000001"));
    }

    [Fact]
    public void ProductQuery_OnADatabaseWithoutProducts_FindsNothing()
    {
        using (var conn = Open())
        {
            conn.Execute("CREATE TABLE recipes (id TEXT)");
        }

        Assert.Null(new SqliteProductQuery($"Data Source={Db};Pooling=False").Find("7610000000001"));
    }

    [Fact]
    public void ReadSide_ReadsStorageRulesFromTheContractColumns_AndNoneWithoutTheTable()
    {
        var rules = new SqliteStorageRules($"Data Source={Db};Pooling=False");
        using (var conn = Open())
        {
            conn.Execute("CREATE TABLE recipes (id TEXT)");
        }

        Assert.Empty(rules.All());

        File.Delete(Db);
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO storage_rules (id, position, words_json, unless_json, opened_days, source, source_url) VALUES
                ('milk', 1, '["milch"]', '["kokosmilch"]', 5, 'Chart', 'https://example.org/b'),
                ('sour-cream', 0, '["sauerrahm"]', '[]', 14, 'Chart', 'https://example.org/a')
                """);
        }

        var read = rules.All();
        Assert.Equal(["sour-cream", "milk"], read.Select(r => r.Id));
        Assert.Equal(["kokosmilch"], read[1].Unless);
        Assert.Equal(5, read[1].OpenedDays);
        Assert.Equal("https://example.org/b", read[1].SourceUrl);
    }

    [Fact]
    public void ReadSide_ReadsFreezerRulesFromTheContractColumns_AndNoneWithoutTheTable()
    {
        var rules = new SqliteStorageRules($"Data Source={Db};Pooling=False");
        using (var conn = Open())
        {
            conn.Execute("CREATE TABLE recipes (id TEXT)");
        }

        Assert.Empty(rules.Freezer());

        File.Delete(Db);
        using var contract = Contract();
        CreateFromContract(contract);
        using (var conn = Open())
        {
            conn.Execute("""
                INSERT INTO freezer_rules (id, position, words_json, unless_json, frozen_months, source, source_url) VALUES
                ('cooked-dish', 1, '[]', '[]', 2, 'Chart', 'https://example.org/b'),
                ('pizza', 0, '["pizza"]', '[]', 1, 'Chart', 'https://example.org/a')
                """);
        }

        var read = rules.Freezer();
        Assert.Equal(["pizza", "cooked-dish"], read.Select(r => r.Id));
        Assert.Empty(read[1].Words);
        Assert.Equal(2, read[1].FrozenMonths);
        Assert.Equal("https://example.org/b", read[1].SourceUrl);
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection($"Data Source={Db};Pooling=False");
        conn.Open();
        return conn;
    }

    private void CreateFromContract(JsonDocument contract)
    {
        using var conn = Open();
        foreach (var table in contract.RootElement.GetProperty("tables").EnumerateObject())
        {
            var columns = table.Value.EnumerateArray().Select(c => $"{c.GetProperty("name").GetString()} {c.GetProperty("type").GetString()}");
            conn.Execute($"CREATE TABLE {table.Name} ({string.Join(", ", columns)})");
        }

        conn.Execute($"PRAGMA user_version = {contract.RootElement.GetProperty("schemaVersion").GetInt32()}");
        conn.Execute($"""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json,
                instructions_json, flags_version, origin, ingested_at, tags_json, first_ingested_at, servings)
            VALUES ('a', 'Gratin', 'manual', 0, 0, '[]', '[]', '["Backen."]', {RecipeDbSchema.FlagsVersion}, 'text',
                '2026-12-07T10:00:00', '[]', '2026-12-07T10:00:00', 4)
            """);
    }

    private static JsonDocument Contract()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "data", "recipes-db-contract.json");
            if (File.Exists(file))
            {
                return JsonDocument.Parse(File.ReadAllText(file));
            }
        }

        throw new InvalidOperationException("data/recipes-db-contract.json not found above the test binaries.");
    }
}
