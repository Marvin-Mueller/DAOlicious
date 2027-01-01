using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Drawn icons of the shopping list, found by stored names (docs/features/ingredient-icons.md).</summary>
public sealed class ShoppingIconsTests : IDisposable
{
    private const string Db = "Data Source=test_shopping_icons;Mode=Memory;Cache=Shared";
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tomate"] = "tomato",
        ["Zwiebeln"] = "onion",
        ["Milch"] = "milk",
        ["Kohl"] = "cabbage",
        ["Ei"] = "egg",
    };

    private readonly SqliteConnection _connection = new(Db);

    public ShoppingIconsTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER, ingested_at TEXT NOT NULL)
        """);
    }

    public void Dispose() => _connection.Dispose();

    [Theory]
    [InlineData("Tomate", "tomato")]
    [InlineData(" tomaten ", "tomato")]
    [InlineData("Bio-Tomaten", "tomato")]
    [InlineData("Bio Milch", "milk")]
    [InlineData("Zwiebel", "onion")]
    [InlineData("Milchreis", null)]
    [InlineData("Kohle", null)]
    [InlineData("Kohlen", null)]
    [InlineData("Eis", null)]
    [InlineData("Bio", null)]
    [InlineData("WC-Papier", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void For_TakesOnlyTheSameFood(string? name, string? expected) =>
        Assert.Equal(expected, ShoppingIcons.For(name, Known));

    [Fact]
    public void IngredientIcons_TakeNamesAndSubstitutes_ThatAlwaysHaveTheSameIcon()
    {
        Insert("a", [("200 g Rahm", "sahne", "cream"), ("1 Paprika", "gemüse allgemein", "bell-pepper"), ("Salz", "salz", null)], ("Hafercreme", "carton"));
        Insert("b", [("1 Zucchini", "gemüse allgemein", "zucchini"), ("1 Paprika", "paprikapulver", null)], ("Reisnudeln", null));

        var icons = new SqliteRecipeQuery(Db).IngredientIcons();

        Assert.Equal("cream", icons["Sahne"]);
        Assert.Equal("carton", icons["hafercreme"]);
        Assert.Equal("zucchini", icons["Zucchini"]);
        Assert.False(icons.ContainsKey("gemüse allgemein"));
        Assert.False(icons.ContainsKey("Paprika"));
        Assert.False(icons.ContainsKey("Salz"));
        Assert.False(icons.ContainsKey("Reisnudeln"));
    }

    private void Insert(string id, (string Raw, string Canonical, string? Icon)[] lines, (string Name, string? Icon) substitute)
    {
        var ingredients = JsonSerializer.Serialize(lines.Select(l => new { raw = l.Raw, canonical_name = l.Canonical, role = "Supporting", icon = l.Icon }));
        var flags = JsonSerializer.Serialize(new[] { new { display_name = "X", role = "Supporting", suggested_substitution = new { to_display = substitute.Name, icon = substitute.Icon } } });
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
            VALUES (@id, @id, 'https://example.com', 0, 0, @ingredients, @flags, '2026-12-07T10:00:00Z')
        """, new { id, ingredients, flags });
    }
}
