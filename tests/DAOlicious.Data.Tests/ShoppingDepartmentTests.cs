using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Store departments on the shopping list (ADR 0024): read from the DB, carried to the list, sorted.</summary>
public sealed class ShoppingDepartmentTests : IDisposable
{
    private const string Db = "Data Source=test_departments;Mode=Memory;Cache=Shared";
    private static readonly ShoppingPerson LactoseOnly = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));
    private readonly SqliteConnection _connection;
    private int _next;

    public ShoppingDepartmentTests()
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

    private ShoppingEntry Entry(string name, string? department, bool done = false) =>
        new(NewId(), name, null, null, null, [], false, null, null, done, Department: department);

    private static ShoppingLine Line(string name, string department) =>
        new(name, name, "", [], [], false, [], false, null, department);

    private RecipeDetail Store(string ingredientsJson, string flagsJson)
    {
        _connection.Execute(
            "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at) " +
            "VALUES ('g', 'Gratin', 'https://example.org/g', 1, 0, @i, @f, '2026-12-07')",
            new { i = ingredientsJson, f = flagsJson });
        return new SqliteRecipeQuery(Db).GetById("g")!;
    }

    private const string Lines = """
        [ { "raw": "800 g Kartoffeln", "canonical_name": "kartoffel", "amount": 800, "unit": "g", "role": "Defining", "department": "produce" },
          { "raw": "200 ml Sahne", "canonical_name": "sahne", "amount": 200, "unit": "ml", "role": "Supporting", "department": "dairy" } ]
        """;

    private const string CreamFlag = """
        [ { "display_name": "Sahne", "role": "Supporting", "histamine_class": "WellTolerated", "mechanisms": [],
            "freshness_dependent": false, "lactose": "High", "canonical_name": "sahne",
            "suggested_substitution": { "to_display": "Hafersahne", "context": "Any", "quality": "Acceptable", "note": "", "department": "chilled" } } ]
        """;

    [Fact]
    public void Departments_AreReadFromLinesAndSubstitutes()
    {
        var recipe = Store(Lines, CreamFlag);

        Assert.Equal(["produce", "dairy"], recipe.Ingredients.Select(i => i.Department));
        Assert.Equal("chilled", recipe.Flags[0].SuggestedSubstitution?.Department);
    }

    [Fact]
    public void OldRows_WithoutDepartment_ReadAsNull()
    {
        var recipe = Store("""[ { "raw": "1 Ei", "canonical_name": "ei", "amount": 1, "unit": null, "role": "Supporting" } ]""", "[]");

        Assert.Null(Assert.Single(recipe.Ingredients).Department);
        Assert.Equal(ShoppingDepartments.Other, Assert.Single(ShoppingList.Merge(ShoppingList.FromRecipe(recipe, [Guest], NewId))).Department);
    }

    [Fact]
    public void SwappedLine_TakesTheSubstitutesDepartment_OthersKeepTheirLine()
    {
        var recipe = Store(Lines, CreamFlag);

        var entries = ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId);
        var unswapped = ShoppingList.FromRecipe(recipe, [Guest], NewId);

        Assert.Equal("chilled", Assert.Single(entries, e => e.Name == "Hafersahne").Department);
        Assert.Equal("produce", Assert.Single(entries, e => e.Name == "Kartoffeln").Department);
        Assert.Equal("dairy", Assert.Single(unswapped, e => e.Name == "Sahne").Department);
    }

    [Fact]
    public void SwappedLine_WhoseSubstituteHasNoKnownDepartment_KeepsTheOriginalShelf()
    {
        var recipe = Store(Lines, CreamFlag.Replace("\"department\": \"chilled\"", "\"department\": \"other\"", StringComparison.Ordinal));

        var entries = ShoppingList.FromRecipe(recipe, [LactoseOnly], NewId);

        Assert.Equal("dairy", Assert.Single(entries, e => e.Name == "Hafersahne").Department);
    }

    [Fact]
    public void Merge_SortsOpenLinesByWalkingOrder_ThenName()
    {
        var lines = ShoppingList.Merge(
        [
            Entry("Zucker", "pantry"), Entry("Milch", "dairy"), Entry("Batterien", null),
            Entry("Äpfel", "produce"), Entry("Birnen", "produce"), Entry("Brot", "bakery", done: true),
        ]);

        Assert.Equal(["Äpfel", "Birnen", "Milch", "Zucker", "Batterien", "Brot"], lines.Select(l => l.Name));
    }

    [Fact]
    public void Merge_TakesTheMostFrequentKnownDepartment()
    {
        var lines = ShoppingList.Merge(
        [
            new(NewId(), "Butter", 1, null, null, [], false, null, null, false, Department: null),
            new(NewId(), "butter", 1, null, null, [], false, null, null, false, Department: "dairy"),
        ]);

        Assert.Equal("dairy", Assert.Single(lines).Department);
    }

    [Fact]
    public void ByDepartment_GroupsInWalkingOrder_UnknownKeysAsOther()
    {
        var groups = ShoppingList.ByDepartment([Line("Salz", "spices"), Line("Seife", "household"), Line("Apfel", "produce"), Line("Pfeffer", "spices")]);

        Assert.Equal(["produce", "spices", "other"], groups.Select(g => g.Department));
        Assert.Equal(["Salz", "Pfeffer"], groups[1].Lines.Select(l => l.Name));
    }

    [Fact]
    public void Order_EndsWithOther_AndRankKnowsEveryKey()
    {
        Assert.Equal(ShoppingDepartments.Other, ShoppingDepartments.Order[^1]);
        Assert.Equal(0, ShoppingDepartments.Rank("produce"));
        Assert.Equal(ShoppingDepartments.Order.Count - 1, ShoppingDepartments.Rank("unknown"));
        Assert.Equal(ShoppingDepartments.Order.Count - 1, ShoppingDepartments.Rank(null));
    }
}
