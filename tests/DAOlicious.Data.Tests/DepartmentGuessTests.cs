using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Guessing the department of an own shopping list entry from stored names.</summary>
public sealed class DepartmentGuessTests : IDisposable
{
    private const string Db = "Data Source=test_department_guess;Mode=Memory;Cache=Shared";
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tomate"] = "produce",
        ["Tomatenmark"] = "pantry",
        ["Ei"] = "chilled",
        ["Milch"] = "dairy",
    };

    private readonly SqliteConnection _connection = new(Db);

    public DepartmentGuessTests()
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
    [InlineData("Tomate", "produce")]
    [InlineData(" milch ", "dairy")]
    [InlineData("Bio-Tomaten", "produce")]
    [InlineData("Tomatenmark (Tube)", "pantry")]
    [InlineData("Eis", "other")]
    [InlineData("Batterien", "other")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    public void Guess_TakesAStoredName_TheLongestFirst(string? name, string expected) =>
        Assert.Equal(expected, ShoppingDepartments.Guess(name, Known));

    [Fact]
    public void IngredientDepartments_TakeTheMostFrequentKnownOne_PerName()
    {
        Insert("a", ("Zwiebel", "produce"), ("Sahne", "dairy"), ("Salz", null));
        Insert("b", ("zwiebel", "produce"), ("Sahne", "chilled"));
        Insert("c", ("Zwiebel", "pantry"), ("Sahne", "unknown"));

        var map = new SqliteRecipeQuery(Db).IngredientDepartments();

        Assert.Equal("produce", map["ZWIEBEL"]);
        Assert.Equal("dairy", map["Sahne"]);
        Assert.False(map.ContainsKey("Salz"));
    }

    [Fact]
    public void IngredientIcons_AreFoundByTheNameOnTheList()
    {
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
            VALUES ('a', 'a', 'https://example.com', 0, 0,
                '[{"raw":"800 g Kartoffeln","canonical_name":"kartoffel","amount":800,"unit":"g","role":"Defining","icon":"potato"},{"raw":"Salz","canonical_name":"salz","role":"Supporting"}]',
                '[]', '2026-12-07T10:00:00Z')
        """);

        var icons = new SqliteRecipeQuery(Db).IngredientIcons();

        Assert.Equal("potato", icons[ShoppingList.KeyOf("Kartoffeln")]);
        Assert.Equal("potato", icons[ShoppingList.KeyOf("Kartoffel")]);
        Assert.False(icons.ContainsKey(ShoppingList.KeyOf("Salz")));
    }

    private void Insert(string id, params (string Canonical, string? Department)[] lines)
    {
        var json = JsonSerializer.Serialize(lines.Select(l => new { raw = l.Canonical, canonical_name = l.Canonical, role = "Supporting", department = l.Department }));
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
            VALUES (@id, @id, 'https://example.com', 0, 0, @ing, '[]', '2026-12-07T10:00:00Z')
        """, new { id, ing = json });
    }
}
