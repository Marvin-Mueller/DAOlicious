using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Product hints of substitutes: read from flags_json, localized, carried onto the shopping list.</summary>
public sealed class ProductHintTests : IDisposable
{
    private const string Db = "Data Source=test_product_hints;Mode=Memory;Cache=Shared";
    private static readonly ShoppingPerson LactoseOnly = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));
    private readonly SqliteConnection _connection;
    private int _next;

    public ProductHintTests()
    {
        _connection = new SqliteConnection(Db);
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL)
            """);
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    private string NewId() => $"e{++_next}";

    private const string Lines = """
        [ { "raw": "200 ml Sahne", "canonical_name": "sahne", "amount": 200, "unit": "ml", "role": "Supporting" } ]
        """;

    private const string CreamFlag = """
        [ { "display_name": "Sahne", "role": "Supporting", "histamine_class": "WellTolerated", "mechanisms": [],
            "freshness_dependent": false, "lactose": "High", "canonical_name": "sahne",
            "suggested_substitution": { "to_display": "Laktosefreie Sahne", "context": "Any", "quality": "Equivalent", "note": "",
              "product": "Im Kühlregal", "product_names": { "en": "In the chiller" } } } ]
        """;

    private RecipeDetail Store(string flagsJson)
    {
        _connection.Execute(
            "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at) " +
            "VALUES ('p', 'Gratin', 'https://example.org/p', 1, 0, @i, @f, '2026-12-07')",
            new { i = Lines, f = flagsJson });
        return new SqliteRecipeQuery(Db).GetById("p")!;
    }

    [Fact]
    public void Product_IsRead_AndLocalized()
    {
        var flag = Store(CreamFlag).Flags[0];

        Assert.Equal("Im Kühlregal", flag.SuggestedSubstitution!.Product);
        Assert.Equal("In the chiller", RecipeTranslations.Localize(flag, new ContentLanguage(["en"])).SuggestedSubstitution!.Product);
    }

    [Fact]
    public void OldRows_WithoutProduct_ReadAsNull()
    {
        var recipe = Store(CreamFlag.Replace("\"product\": \"Im Kühlregal\", \"product_names\": { \"en\": \"In the chiller\" }", "\"department\": null", StringComparison.Ordinal));

        Assert.Null(recipe.Flags[0].SuggestedSubstitution!.Product);
        Assert.Empty(Assert.Single(ShoppingList.Merge(ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId))).Hints!);
    }

    [Fact]
    public void SwappedLine_CarriesTheHint_UnswappedLineDoesNot()
    {
        var recipe = Store(CreamFlag);

        var swapped = Assert.Single(ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId));
        var unswapped = Assert.Single(ShoppingList.FromRecipe(recipe, [Guest], NewId));

        Assert.Equal("Laktosefreie Sahne", swapped.Name);
        Assert.Equal("Im Kühlregal", swapped.Hint);
        Assert.Null(unswapped.Hint);
    }

    [Fact]
    public void LabelCheck_GivesNoHint_LikeTheRecipePage()
    {
        var recipe = Store(CreamFlag.Replace("\"note\": \"\",", "\"note\": \"\", \"label_check\": true,", StringComparison.Ordinal));

        Assert.True(recipe.Flags[0].SuggestedSubstitution!.LabelCheck);
        Assert.All(ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId), e => Assert.Null(e.Hint));
    }

    [Fact]
    public void Merge_ListsEachHintOnce()
    {
        var lines = ShoppingList.Merge(
        [
            new(NewId(), "Laktosefreie Sahne", 1, null, null, [], false, null, null, false, Hint: "Im Kühlregal"),
            new(NewId(), "laktosefreie sahne", 1, null, null, [], false, null, null, false, Hint: "im kühlregal"),
            new(NewId(), "Laktosefreie Sahne", 1, null, null, [], false, null, null, false),
        ]);

        Assert.Equal(["Im Kühlregal"], Assert.Single(lines).Hints);
    }
}
