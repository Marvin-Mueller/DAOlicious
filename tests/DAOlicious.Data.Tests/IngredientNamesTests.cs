using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Suggestions for "Mag nicht": the canonical names stored with the recipes.</summary>
public sealed class IngredientNamesTests : IDisposable
{
    private const string Db = "Data Source=test_ingredient_names;Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _connection = new(Db);

    public IngredientNamesTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', ingested_at TEXT NOT NULL,
                prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT)
        """);
        Insert("a", ("2 Zwiebeln", "zwiebel"), ("Olivenöl", "olivenöl"), ("1 Zwiebel, rot", "Zwiebel"), ("Salz", ""));
        Insert("b", ("Oliven", "oliven"), ("1 Zwiebel", "zwiebel"), ("Äpfel", "apfel"));
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void IngredientNames_AreDistinct_SortedGerman_WithoutEmptyNames()
    {
        var names = new SqliteRecipeQuery(Db).IngredientNames();

        Assert.Equal(["apfel", "oliven", "olivenöl", "zwiebel"], names);
    }

    [Fact]
    public void TranslatedIngredients_NamesEveryFood_InEveryStoredLanguage()
    {
        _connection.Execute("CREATE TABLE recipe_translations (recipe_id TEXT, lang TEXT, title TEXT, ingredients_json TEXT, instructions_json TEXT)");
        _connection.Execute("""
            INSERT INTO recipe_translations VALUES
                ('b', 'en', 'B', '[{"text":"Olives","item":"olives"},{"text":"1 onion","item":"onion"},{"text":"Apples","item":"apples"}]', '[]'),
                ('b', 'es', 'B', '[{"text":"Aceitunas","item":"aceitunas"},{"text":"1 cebolla","item":"cebolla"},{"text":"Manzanas","item":"manzanas"}]', '[]'),
                ('a', 'en', 'A', '[{"text":"old","item":"old"}]', '[]')
        """);

        var names = new SqliteRecipeQuery(Db).TranslatedIngredients();

        Assert.Equal(["onion", "cebolla"], names["zwiebel"]);
        Assert.Empty(names["olivenöl"]);
        Assert.DoesNotContain(names.Values, n => n.Contains("old"));
    }

    [Fact]
    public void IngredientNames_KeepTheMostFrequent_WhenCapped()
    {
        var names = new SqliteRecipeQuery(Db).IngredientNames(max: 1);

        Assert.Equal(["zwiebel"], names);
    }

    [Fact]
    public void IngredientNames_AreCached_UntilARecipeIsAdded()
    {
        var query = new SqliteRecipeQuery(Db);
        Assert.Same(query.IngredientNames(), query.IngredientNames());

        Insert("c", ("Kapern", "kaper"));

        Assert.Contains("kaper", query.IngredientNames());
    }

    private void Insert(string id, params (string Raw, string Canonical)[] lines)
    {
        var json = JsonSerializer.Serialize(lines.Select(l => new { raw = l.Raw, canonical_name = l.Canonical, role = "Supporting" }));
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
            VALUES (@id, @id, 'https://example.com', 0, 0, @ing, '[]', '2026-12-07T10:00:00Z')
        """, new { id, ing = json });
    }
}
