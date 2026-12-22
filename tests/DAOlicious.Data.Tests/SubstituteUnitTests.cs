using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// A substitute in its own unit ("6 Blatt Gelatine" → "¾ TL Agar-Agar"): the adapted line, the
/// steps, the cooked sheet and the shopping list all use the substitute's unit, scaled once.
/// </summary>
public sealed class SubstituteUnitTests
{
    private static readonly UnitSwapDto PerSheets = new(["Blatt", "Bl"], 6, 0.75, "TL");

    private static readonly SubstitutionDto Agar = new(
        "Agar-Agar", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []),
        Units: [PerSheets]);

    private static readonly ShoppingPerson Veggie = new("Robin", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Meat));

    private static int _next;
    private static string NewId() => $"u{Interlocked.Increment(ref _next)}";

    private static RecipeDetail Panna(string raw = "6 Blatt Gelatine", double amount = 6, string? unit = "Blatt") => new(
        "panna", "Panna cotta", "manual", Verdict.Yellow, false,
        [new("500 ml Laktosefreie Sahne", "sahne", 500, "ml", "Defining"), new(raw, "gelatine", amount, unit, "Supporting")],
        [new("Gelatine", "Supporting", "WellTolerated", [], false, "None", Agar, Contains: ["Meat"], Alternatives: [Agar], CanonicalName: "gelatine")],
        ["Die Gelatine einweichen und in der warmen Sahne auflösen."]);

    [Fact]
    public void Line_InSheets_TakesTheSubstitutesOwnUnit()
    {
        var adapted = AdaptedRecipe.For(Panna())!;

        var line = Assert.Single(adapted.Lines);
        Assert.Equal("¾ TL ", line.Segments[0].Text);
        Assert.Equal("Agar-Agar", line.Segments[1].Substitute);
    }

    [Theory]
    [InlineData("10 Walnüsse", 10, 4, "40 g ")]
    [InlineData("12 Baumnusshälften", 12, 2, "25 g ")]
    // 12 halves are 24 g, rounded to a kitchen amount.
    public void NutsInPieces_BecomeGramsOfSeeds_NotAsManySeeds(string raw, double count, double grams, string amount)
    {
        var segments = Assert.Single(AdaptedRecipe.For(Walnuts(raw, count, grams))!.Lines).Segments;

        Assert.Equal([amount, "Gemahlene Kürbiskerne"], segments.Select(s => s.Substitute ?? s.Text));
    }

    [Theory]
    [InlineData("Walnüsse zum Garnieren", "Gemahlene Kürbiskerne zum Garnieren")]
    [InlineData("einige Walnüsse", "einige Gemahlene Kürbiskerne")]
    public void LineWithoutAnAmount_KeepsItsWording_AndGetsNoStrayUnit(string raw, string adapted)
    {
        var cake = Walnuts(raw, null, 4);
        var result = AdaptedRecipe.For(cake)!;

        Assert.Equal(adapted, string.Concat(Assert.Single(result.Lines).Segments.Select(s => s.Substitute ?? s.Text)));
        Assert.Null(result.MarkStep("Walnüsse hacken").Single(s => s.Substitute is not null).InUnit);
        Assert.Null(Pantry.Cooked(cake, 1, result)[0].Unit);

        var nutFree = new ShoppingPerson("Robin", new IntoleranceSettings(false, false, false, Avoid: FoodTraits.TreeNuts));
        var bought = Assert.Single(ShoppingList.FromRecipe(cake, [nutFree], NewId), e => e.Replaces == "Walnüsse");
        Assert.Equal(("Gemahlene Kürbiskerne", null, null), (bought.Name, bought.Amount, bought.Unit));
    }

    private static RecipeDetail Walnuts(string raw, double? count, double grams)
    {
        var seeds = new SubstitutionDto(
            "Gemahlene Kürbiskerne", "Baking", "Noticeable", "",
            Remaining: new LoadDto("WellTolerated", false, "None", [], []),
            Units: [new(["Stück", "Stk"], 1, grams, "g")]);
        return Panna() with
        {
            Ingredients = [new(raw, "walnuss", count, null, "Supporting")],
            Flags = [new("Walnüsse", "Supporting", "WellTolerated", [], false, "None", seeds, Contains: ["TreeNuts"], Alternatives: [seeds], CanonicalName: "walnuss")],
        };
    }

    [Fact]
    public void Line_ScalesWithThePortions_InTheNewUnit()
    {
        var adapted = AdaptedRecipe.For(Panna(), portionFactor: 2)!;

        Assert.Equal("1 ½ TL ", Assert.Single(adapted.Lines).Segments[0].Text);
    }

    [Fact]
    public void Step_NamesTheUnitChange_NotARatio()
    {
        var adapted = AdaptedRecipe.For(Panna())!;

        var mark = adapted.Steps[0].Single(s => s.Substitute is not null);
        Assert.Equal(PerSheets, mark.InUnit);
        Assert.False(mark.HasRatio);
        Assert.Equal(PerSheets, adapted.MarkStep("Gelatine ausdrücken").Single(s => s.Substitute is not null).InUnit);
    }

    [Fact]
    public void Line_InAnotherUnit_KeepsItsOwnUnit()
    {
        // Gelatine in grams has no conversion: the line stays as written, no unit change in the step.
        var adapted = AdaptedRecipe.For(Panna("10 g Gelatine", 10, "g"))!;

        Assert.Equal(["10 g ", "Gelatine"], Assert.Single(adapted.Lines).Segments.Select(s => s.Text));
        Assert.Null(adapted.Steps[0].Single(s => s.Substitute is not null).InUnit);
    }

    [Theory]
    [InlineData("Blatt", true)]
    [InlineData("Bl.", true)]
    [InlineData("blatt", true)]
    [InlineData("g", false)]
    [InlineData(null, false)]
    public void Unit_MatchesItsNames(string? unit, bool matches) =>
        Assert.Equal(matches, PerSheets.Matches(unit));

    [Fact]
    public void Pieces_MatchALineWithoutUnit()
    {
        var perEgg = new UnitSwapDto(["Stück", "Stk"], 1, 3, "EL");

        Assert.True(perEgg.Matches(null));
        Assert.True(perEgg.Matches("Stk."));
        Assert.Equal(new SubstituteMeasure(3, "EL", perEgg), new SubstitutionDto("Aquafaba", "Baking", "Noticeable", "", Units: [perEgg]).MeasureFor(null, 2));
    }

    [Fact]
    public void Measure_WithoutAMatchingUnit_IsTheRatioInTheOriginalsUnit() =>
        Assert.Equal(new SubstituteMeasure(0.5, "g", null), (Agar with { Ratio = 0.5 }).MeasureFor("g", 10));

    [Fact]
    public void CookedSheet_UsesTheSubstituteInItsUnit()
    {
        var recipe = Panna();

        var gelatine = Pantry.Cooked(recipe, 1, AdaptedRecipe.For(recipe))[1];

        Assert.Equal(("Agar-Agar", 0.75, "TL"), (gelatine.Name, gelatine.Amount!.Value, gelatine.Unit));
    }

    [Fact]
    public void ShoppingList_BuysTheSubstituteInItsUnit()
    {
        var entries = ShoppingList.FromRecipe(Panna(), [Veggie], NewId, portions: 8, servings: 4);

        var agar = Assert.Single(entries, e => e.Replaces == "Gelatine");
        Assert.Equal(("Agar-Agar", 1.5, "TL"), (agar.Name, agar.Amount!.Value, agar.Unit));
    }

    [Fact]
    public void Units_AreReadFromFlags_AndBrokenEntriesAreDropped()
    {
        const string Db = "Data Source=test_substitute_units;Mode=Memory;Cache=Shared";
        using var connection = new SqliteConnection(Db);
        connection.Open();
        connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL)
            """);
        const string Lines = """[ { "raw": "6 Blatt Gelatine", "canonical_name": "gelatine", "amount": 6, "unit": "Blatt", "role": "Supporting" } ]""";
        const string Flags = """
            [ { "display_name": "Gelatine", "role": "Supporting", "histamine_class": "WellTolerated", "mechanisms": [],
                "freshness_dependent": false, "lactose": "None", "canonical_name": "gelatine", "contains": ["Meat"],
                "suggested_substitution": { "to_display": "Agar-Agar", "context": "Any", "quality": "Acceptable", "note": "",
                    "units": [ { "from": ["Blatt"], "per": 6, "amount": 0.75, "unit": "TL" }, { "from": [], "per": 1, "amount": 1, "unit": "g" } ] },
                "alternatives": [ { "to_display": "Agar-Agar", "context": "Any", "quality": "Acceptable", "note": "" } ] } ]
            """;
        connection.Execute(
            "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at) " +
            "VALUES ('g', 'Panna cotta', 'https://example.org/g', 1, 0, @i, @f, '2026-12-09')",
            new { i = Lines, f = Flags });

        var flag = new SqliteRecipeQuery(Db).GetById("g")!.Flags[0];

        var unit = Assert.Single(flag.SuggestedSubstitution!.Units!);
        Assert.Equal((6.0, 0.75, "TL"), (unit.Per, unit.Amount, unit.Unit));
        Assert.Equal(["Blatt"], unit.From);
        Assert.Null(flag.Alternatives![0].Units);
    }
}
