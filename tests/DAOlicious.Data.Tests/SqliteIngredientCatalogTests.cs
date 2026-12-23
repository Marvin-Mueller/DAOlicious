using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>"Check ingredient" against the DB: recipes in the trash and the flags format.</summary>
public sealed class SqliteIngredientCatalogTests : IDisposable
{
    private const string Connection = "Data Source=test_ingredient_catalog;Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _connection = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public SqliteIngredientCatalogTests()
    {
        _connection.Open();
        _connection.Execute($$"""
            CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT, flags_json TEXT, ingredients_json TEXT, flags_version INTEGER);
            INSERT INTO recipes VALUES
              ('old', 'Alt', '[]', '[{"raw":"Weizenmehl","canonical_name":"weizenmehl","role":"Supporting"}]', 3),
              ('new', 'Neu', '[]', '[{"raw":"Reis","canonical_name":"reis","role":"Supporting"}]', {{RecipeDbSchema.FlagsVersion}}),
              ('gone', 'Weg', '[]', '[{"raw":"Quinoa","canonical_name":"quinoa","role":"Supporting"}]', {{RecipeDbSchema.FlagsVersion}});
            """);
    }

    public void Dispose()
    {
        _connection.Close();
        _connection.Dispose();
    }

    [Fact]
    public void RecipesInTheTrash_DoNotCount()
    {
        Assert.NotNull(_query.FindIngredient("Quinoa"));
        Assert.Null(_query.FindIngredient("Quinoa", excludeIds: new HashSet<string> { "gone" }));
    }

    [Fact]
    public void Ingredients_AreAllTheRecipesKnow_WithoutTheTrash() =>
        Assert.Equal(["reis", "weizenmehl"], _query.Ingredients(new HashSet<string> { "gone" }).Select(i => i.CanonicalName));

    [Fact]
    public void IngredientsOnlyInOlderRows_AreMarked_AndNeverGreenForAGlutenFreePerson()
    {
        var flour = _query.FindIngredient("Weizenmehl")!;
        Assert.True(flour.LegacyOnly);
        Assert.False(_query.FindIngredient("Reis")!.LegacyOnly);

        var advice = IngredientCatalog.AdviceFor(flour, new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Gluten));
        Assert.NotEqual(Verdict.Green, advice.Verdict);
        Assert.True(advice.OldRating);
    }
}
