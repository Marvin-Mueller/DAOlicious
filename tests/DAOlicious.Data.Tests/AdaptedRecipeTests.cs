using DAOlicious.Data;
using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>The derived adapted view (ADR 0034): whole words only, ratio scales, every change counted.</summary>
public sealed class AdaptedRecipeTests
{
    private static SubstitutionDto Sub(string to, double? ratio = null, bool labelCheck = false) =>
        new(to, "Any", "Equivalent", "", LabelCheck: labelCheck, Ratio: ratio);

    private static FlaggedIngredientDto Flag(string display, string canonical, SubstitutionDto? sub) =>
        new(display, "Supporting", "WellTolerated", [], false, "High", sub, CanonicalName: canonical);

    private static RecipeIngredientDto Line(string raw, string canonical, double? amount = null, string? unit = null) =>
        new(raw, canonical, amount, unit, "Supporting");

    private static RecipeDetail Recipe(
        IReadOnlyList<RecipeIngredientDto> lines,
        IReadOnlyList<FlaggedIngredientDto> flags,
        IReadOnlyList<string> steps,
        Verdict verdict = Verdict.Yellow) =>
        new("r", "Gratin", "https://example.org/r", verdict, false, lines, flags, steps);

    private static readonly RecipeIngredientDto Cream = Line("200 ml Sahne", "sahne", 200, "ml");
    private static readonly FlaggedIngredientDto CreamFlag = Flag("Sahne", "sahne", Sub("Laktosefreie Sahne"));

    [Fact]
    public void Line_TakesTheSubstitute_AndNamesTheOriginal()
    {
        var adapted = AdaptedRecipe.For(Recipe([Line("1 kg Kartoffeln", "kartoffel", 1, "kg"), Cream], [CreamFlag], []))!;

        var line = Assert.Single(adapted.Lines);
        Assert.Equal(1, line.Index);
        Assert.Equal("Sahne", line.Original);
        Assert.Equal(["200 ml ", "Sahne"], line.Segments.Select(s => s.Text));
        Assert.Equal("Laktosefreie Sahne", line.Segments[1].Substitute);
    }

    [Fact]
    public void AProblemOfTheHouseholdsOwnRecipe_ReplacesNoLineOfThisOne()
    {
        var carried = CreamFlag with { Via = "own-sauce" };

        Assert.Null(AdaptedRecipe.For(Recipe([Cream], [carried], ["Sahne zugeben."])));
        var butter = Flag("Butter", "butter", Sub("Laktosefreie Butter"));
        var adapted = AdaptedRecipe.For(Recipe([Cream, Line("50 g Butter", "butter", 50, "g")], [carried, butter], []))!;
        Assert.Equal(1, Assert.Single(adapted.Lines).Index);
    }

    [Fact]
    public void Step_MarksWholeWordsOnly()
    {
        var adapted = AdaptedRecipe.For(Recipe([Cream], [CreamFlag],
            ["Kartoffeln und Sahne mischen.", "Die Sahnesauce abschmecken.", "SAHNE: nach Geschmack."]))!;

        Assert.Equal("Laktosefreie Sahne", adapted.Steps[0].Single(s => s.Substitute is not null).Substitute);
        Assert.All(adapted.Steps[1], s => Assert.Null(s.Substitute));
        Assert.Equal("SAHNE", adapted.Steps[2].Single(s => s.Substitute is not null).Text);
        Assert.Equal(2, adapted.ChangedSteps);
        Assert.Equal(1, adapted.ChangedLines);
        Assert.Equal("Kartoffeln und Sahne mischen.", string.Concat(adapted.Steps[0].Select(s => s.Text)));
    }

    [Fact]
    public void Step_MarksTheSwappedFood_WhereTheListDescribesIt_UnlessAKeptLineCouldBeMeant()
    {
        var flag = Flag("Junger Gouda", "junger gouda", Sub("Veganer Reibekäse"));
        var gouda = Line("100 g Junger Gouda", "junger gouda", 100, "g");
        AdaptedRecipe Adapted(params RecipeIngredientDto[] lines)
        {
            return AdaptedRecipe.For(Recipe(lines, [flag], ["Den Gouda darüber verteilen."]))!;
        }

        var step = Assert.Single(Adapted(gouda, Cream).Steps);
        Assert.Equal("Veganer Reibekäse", step.Single(s => s.Text == "Gouda").Substitute);
        Assert.NotNull(Adapted(gouda).SwapOf(flag));
        Assert.Equal(0, Adapted(gouda, Line("50 g Alter Gouda", "alter gouda", 50, "g")).ChangedSteps);
    }

    [Theory]
    [InlineData("Frische Tomaten", "tomate", "Getrocknete Tomaten", "Die getrockneten Tomaten hacken.")] // the kept line
    [InlineData("Gehackte Nüsse", "gehackte nüsse", "Mandeln", "Die Nüsse hacken.")]
    [InlineData("Geröstetes Sesamöl", "geröstetes sesamöl", "Sesamöl", "Das Sesamöl erhitzen.")]
    [InlineData("Strudelblätter", "strudelblätter", "Mehl", "Den Strudel backen.")]
    public void Step_KeepsAWordThatMayNotBeTheSwappedFood(string swapped, string canonical, string kept, string step)
    {
        var lines = new[] { Line($"200 g {swapped}", canonical, 200, "g"), Line($"50 g {kept}", kept, 50, "g") };

        Assert.Equal(0, AdaptedRecipe.For(Recipe(lines, [Flag(swapped, canonical, Sub("Ersatz"))], [step]))!.ChangedSteps);
    }

    /// <summary>The ingest rates these crescents as another food, but the flag keeps the word the steps use.</summary>
    [Fact]
    public void Step_MarksCrescents_SwappedOrLeftOut()
    {
        const string step = "Die Hörnchen aufschneiden und füllen.";
        var flag = Flag("Hörnchen", "hörnchen", Sub("Glutenfreie Gebäckhörnchen"));
        var adapted = AdaptedRecipe.For(Recipe([Line("4 Hörnchen", "hörnchen", 4)], [flag], [step]))!;

        Assert.Equal("Glutenfreie Gebäckhörnchen", adapted.Steps[0].Single(s => s.Substitute is not null).Substitute);
        Assert.Equal(["Hörnchen"], AdaptedRecipe.MarkStep(step, null, AdaptedRecipe.NamesOf(flag)).Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Fact]
    public void LongerName_WinsOverAShorterOne()
    {
        var swaps = new[]
        {
            new AdaptedSwap("Sahne", "Laktosefreie Sahne", ["Sahne"], 1),
            new AdaptedSwap("Saure Sahne", "Laktosefreie saure Sahne", ["Saure Sahne"], 1),
        };

        var parts = AdaptedRecipe.Mark("Saure Sahne unterheben", swaps);

        Assert.Equal("Laktosefreie saure Sahne", parts[0].Substitute);
        Assert.Equal("Saure Sahne", parts[0].Text);
    }

    [Fact]
    public void Ratio_ScalesTheAmount_TogetherWithThePortions()
    {
        var flour = Line("40 g Mehl", "mehl", 40, "g");
        var adapted = AdaptedRecipe.For(Recipe([flour], [Flag("Mehl", "mehl", Sub("Speisestärke", ratio: 0.5))], []), portionFactor: 2)!;

        Assert.Equal("40 g ", Assert.Single(adapted.Lines).Segments[0].Text);
    }

    [Fact]
    public void Ratio_Alone_HalvesTheAmount()
    {
        var flour = Line("40 g Mehl", "mehl", 40, "g");
        var adapted = AdaptedRecipe.For(Recipe([flour], [Flag("Mehl", "mehl", Sub("Speisestärke", ratio: 0.5))], []))!;

        Assert.Equal("20 g ", Assert.Single(adapted.Lines).Segments[0].Text);
    }

    [Fact]
    public void Ratio_IsNamedInTheStep_WhereTheStepsAmountStaysTheOriginals()
    {
        var flour = Line("200 g Mehl", "mehl", 200, "g");
        var adapted = AdaptedRecipe.For(Recipe([flour], [Flag("Mehl", "mehl", Sub("Speisestärke", ratio: 0.5))], ["200 g Mehl einrühren."]))!;

        var mark = adapted.Steps[0].Single(s => s.Substitute is not null);
        Assert.True(mark.HasRatio);
        Assert.Equal(0.5, mark.Ratio);
    }

    [Fact]
    public void OneToOne_NamesNoRatio()
    {
        var adapted = AdaptedRecipe.For(Recipe([Line("1 Becher Sahne", "sahne", 1, "Becher")], [CreamFlag], ["Sahne zugeben."]))!;

        Assert.False(adapted.Steps[0].Single(s => s.Substitute is not null).HasRatio);
    }

    [Fact]
    public void LineThatNamesTheOriginalDifferently_KeepsAmountAndUnit()
    {
        var adapted = AdaptedRecipe.For(Recipe([Line("1 Becher Rahm", "sahne", 1, "Becher")], [CreamFlag], []))!;

        var line = Assert.Single(adapted.Lines);
        Assert.Equal("1 Becher ", line.Segments[0].Text);
        Assert.Equal("Laktosefreie Sahne", line.Segments[1].Substitute);
    }

    [Fact]
    public void NoAdaptedView_ForRed_LabelChecks_OrNothingToSwap()
    {
        Assert.Null(AdaptedRecipe.For(Recipe([Cream], [CreamFlag], [], Verdict.Red)));
        Assert.Null(AdaptedRecipe.For(Recipe([Cream], [Flag("Sahne", "sahne", Sub("Sahne", labelCheck: true))], [])));
        Assert.Null(AdaptedRecipe.For(Recipe([Cream], [Flag("Sahne", "sahne", null)], [])));
        Assert.Null(AdaptedRecipe.For(Recipe([Cream], [], ["Sahne mischen."], Verdict.Green)));
    }

    [Fact]
    public void Substitute_WithoutItsBracketNote()
    {
        var adapted = AdaptedRecipe.For(Recipe([Line("1 EL Butter", "butter", 1, "EL")],
            [Flag("Butter", "butter", Sub("Pflanzenöl (z. B. Rapsöl)"))], ["Butter erhitzen."]))!;

        Assert.Equal("Pflanzenöl", adapted.Steps[0][0].Substitute);
    }

    [Fact]
    public void Ratio_IsReadFromFlags_AndMissingMeansOneToOne()
    {
        const string Db = "Data Source=test_adapted_ratio;Mode=Memory;Cache=Shared";
        using var connection = new SqliteConnection(Db);
        connection.Open();
        connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL)
            """);
        const string Lines = """[ { "raw": "40 g Mehl", "canonical_name": "mehl", "amount": 40, "unit": "g", "role": "Supporting" } ]""";
        const string Flags = """
            [ { "display_name": "Mehl", "role": "Supporting", "histamine_class": "WellTolerated", "mechanisms": [],
                "freshness_dependent": false, "lactose": "None", "canonical_name": "mehl", "contains": ["Gluten"],
                "suggested_substitution": { "to_display": "Speisestärke", "context": "Sauce", "quality": "Equivalent", "note": "", "ratio": 0.5 },
                "alternatives": [ { "to_display": "Speisestärke", "context": "Sauce", "quality": "Equivalent", "note": "", "ratio": 0.5 },
                                  { "to_display": "Reismehl", "context": "Any", "quality": "Acceptable", "note": "" } ] } ]
            """;
        connection.Execute(
            "INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at) " +
            "VALUES ('m', 'Sauce', 'https://example.org/m', 1, 0, @i, @f, '2026-12-08')",
            new { i = Lines, f = Flags });

        var flag = new SqliteRecipeQuery(Db).GetById("m")!.Flags[0];

        Assert.Equal(0.5, flag.SuggestedSubstitution!.Ratio);
        Assert.Null(flag.Alternatives![1].Ratio);
    }

    [Fact]
    public void MarkStep_MarksAPieceOfAStep_WithTheSwapsInUse()
    {
        var adapted = AdaptedRecipe.For(Recipe([Cream], [CreamFlag], ["Sahne dazugeben und 10 Minuten köcheln."]))!;

        var piece = adapted.MarkStep(" und die Sahne unterrühren");

        Assert.Equal("Laktosefreie Sahne", piece.Single(s => s.Substitute is not null).Substitute);
        Assert.Equal(" und die Sahne unterrühren", string.Concat(piece.Select(s => s.Text)));
        Assert.Equal(["Sahne"], adapted.Swaps.Select(s => s.Original));
    }

    [Fact]
    public void MarkStep_MarksLeftOutNames_WithTheirEndings()
    {
        var parts = AdaptedRecipe.MarkStep("Tomaten würfeln, Knoblauch hacken, Tomatensauce dazu.", null, ["Tomate", "Knoblauch"]);

        Assert.Equal(["Tomaten", "Knoblauch"], parts.Where(p => p.LeftOut).Select(p => p.Text));
        Assert.Equal("Tomaten würfeln, Knoblauch hacken, Tomatensauce dazu.", string.Concat(parts.Select(p => p.Text)));
    }

    [Theory]
    [InlineData("Die Form mit der geschälten Knoblauchzehe ausreiben.", "Knoblauch", "Knoblauchzehe")]
    [InlineData("Die Tomatenwürfel unterheben.", "Tomate", "Tomatenwürfel")]
    [InlineData("Zwiebelringe goldbraun braten.", "Zwiebel", "Zwiebelringe")]
    [InlineData("KNOBLAUCHZEHEN andrücken.", "Knoblauch", "KNOBLAUCHZEHEN")]
    public void MarkStep_MarksAPieceOfALeftOutFood(string step, string leftOut, string marked)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut]);

        Assert.Equal([marked], parts.Where(p => p.LeftOut).Select(p => p.Text));
        Assert.Equal(step, string.Concat(parts.Select(p => p.Text)));
    }

    [Theory]
    [InlineData("Den Knoblauch durch die Knoblauchpresse drücken.", "Knoblauch", "Knoblauch")]
    [InlineData("Tomatenmark kurz anrösten.", "Tomate", null)]
    [InlineData("Mit Pfefferminze garnieren.", "Pfeffer", null)]
    [InlineData("Zuckererbsen kurz blanchieren.", "Zucker", null)]
    [InlineData("Eischeiben darauflegen.", "Ei", null)]
    public void MarkStep_LeavesOtherCompoundsAlone(string step, string leftOut, string? marked)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut]);

        Assert.Equal(marked is null ? [] : [marked], parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Fact]
    public void Step_MarksAPieceOfAnOriginal_WithItsSubstitute()
    {
        var garlic = Flag("Knoblauch", "knoblauch", Sub("Asafoetida"));
        var adapted = AdaptedRecipe.For(Recipe([Line("1 Knoblauchzehe", "knoblauch", 1)], [garlic],
            ["Die Form mit der Knoblauchzehe ausreiben.", "Die Knoblauchpresse spülen."]))!;

        Assert.Equal("Knoblauchzehe", adapted.Steps[0].Single(s => s.Substitute is not null).Text);
        Assert.All(adapted.Steps[1], s => Assert.Null(s.Substitute));
        Assert.Equal(1, adapted.ChangedSteps);
    }

    [Fact]
    public void MarkStep_KeepsShortNamesExact_AndSubstitutesFirst()
    {
        var adapted = AdaptedRecipe.For(Recipe([Cream], [CreamFlag], ["Ein Ei mit Sahne verquirlen."]));

        var parts = AdaptedRecipe.MarkStep("Ein Ei mit Sahne verquirlen.", adapted, ["Ei", "Sahne"]);

        Assert.Equal(["Ei"], parts.Where(p => p.LeftOut).Select(p => p.Text));
        Assert.Equal("Laktosefreie Sahne", Assert.Single(parts, p => p.Substitute is not null).Substitute);
    }

    [Fact]
    public void MarkStep_WithoutLeftOut_IsTheAdaptedStep()
    {
        var adapted = AdaptedRecipe.For(Recipe([Cream], [CreamFlag], ["Sahne aufkochen."]))!;

        Assert.Equal(adapted.Steps[0], AdaptedRecipe.MarkStep("Sahne aufkochen.", adapted, []));
        Assert.Equal([new AdaptedSegment("Sahne aufkochen.")], AdaptedRecipe.MarkStep("Sahne aufkochen.", null, []));
    }
}
