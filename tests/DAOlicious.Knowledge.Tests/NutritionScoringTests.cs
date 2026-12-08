using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Scores stored at ingest for the original and the default substitution (wish 12e, ADR 0031 point 6).</summary>
public sealed class NutritionScoringTests
{
    private static readonly NutritionCalculator Calculator = new(NutritionKnowledge.LoadDemo());

    private static FlaggedIngredient Flag(string canonical, params Substitution[] candidates) =>
        new("X", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.High, candidates.FirstOrDefault(), Alternatives: candidates, CanonicalName: canonical);

    private static Substitution Sub(string to, bool labelCheck = false) =>
        new("x", to, CookingContext.Any, SubstitutionQuality.Equivalent, "") { LabelCheck = labelCheck };

    [Fact]
    public void FullyCountedRecipe_HasScoresForBothVariants()
    {
        var result = Calculator.Calculate(
            [new("kartoffel", 600, "g"), new("tomate", 400, "g"), new("ei", 4, null), new("sahne", 200, "ml")],
            [Flag("sahne", Sub("Kokosmilch (vollfett)"), Sub("Sahne", labelCheck: true))]);

        var scores = Assert.IsType<NutritionScores>(result.Scores);
        Assert.Equal([0], scores.DefaultPicks);
        Assert.Equal(PlateParts.All, scores.Original.Plate);
        Assert.Equal(PlateParts.All, scores.Default.Plate);
        Assert.InRange(scores.Original.NutriScore, 'A', 'E');
        Assert.InRange(scores.Default.NutriScore, 'A', 'E');
    }

    [Fact]
    public void FlagThatIsNoProblemForTheDefault_KeepsTheOriginal()
    {
        var harmless = new FlaggedIngredient("X", StructuralRole.Supporting, ToleranceClass.WellTolerated,
            HistamineMechanisms.None, false, LactoseLoad.None, Sub("Kokosmilch (vollfett)"),
            Alternatives: [Sub("Kokosmilch (vollfett)")], CanonicalName: "sahne");
        var result = Calculator.Calculate([new("kartoffel", 600, "g"), new("sahne", 200, "ml")], [harmless]);

        var scores = Assert.IsType<NutritionScores>(result.Scores);
        Assert.Equal([null], scores.DefaultPicks);
        Assert.Equal(scores.Original, scores.Default);
    }

    [Fact]
    public void BelowEightyPercentCoverage_NoScores()
    {
        var result = Calculator.Calculate([new("kartoffel", 600, "g"), new("drachenfrucht", 1, null)], []);
        Assert.Null(result.Scores);
    }

    [Fact]
    public void OneSkippedLine_NoScores_EvenAboveEightyPercent()
    {
        // Five lines, one not counted (80 %): the skipped one could be the dish's vegetables.
        var result = Calculator.Calculate(
            [new("kartoffel", 600, "g"), new("ei", 4, null), new("sahne", 200, "ml"), new("tomate", 200, "g"),
             new("drachenfrucht", 1, null)], []);
        Assert.Equal(0.8m, result.Coverage);
        Assert.Null(result.Scores);
    }

    [Fact]
    public void PlainPotatoes_ArePlateStarchOnly_AndScoreWell()
    {
        var scores = Assert.IsType<NutritionScores>(Calculator.Calculate([new("kartoffel", 800, "g")], []).Scores);
        Assert.Equal(PlateParts.Starch, scores.Original.Plate);
        Assert.Equal('A', scores.Original.NutriScore);
    }

    [Fact]
    public void DemoTable_GivesEveryFoodAKnownGroupOrOther()
    {
        var knowledge = NutritionKnowledge.LoadDemo();
        Assert.Equal(FoodGroup.Starch, knowledge.Group("kartoffel-roh"));
        Assert.Equal(FoodGroup.Cheese, knowledge.Group("hartkaese"));
        Assert.Equal(FoodGroup.Other, knowledge.Group("salz"));
        Assert.Equal(FoodGroup.Other, knowledge.Group("unknown"));
    }

    [Fact]
    public void UnknownGroupName_IsAnErrorInTheTable() =>
        Assert.Throws<InvalidOperationException>(() => NutritionKnowledge.FromJson(
            """{"source":"t","foods":[{"id":"x","name":"X","n":[1,1,1,1,1,1,1,1],"group":"rocks"}]}""",
            """{"entries":[]}"""));
}
