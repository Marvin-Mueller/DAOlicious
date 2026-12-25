using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Per-line values, coverage and substitute vectors at ingest (ADR 0031).</summary>
public sealed class NutritionCalculatorTests
{
    private static readonly NutritionCalculator Calculator = new(NutritionKnowledge.LoadDemo());

    private static FlaggedIngredient Flag(string canonical, params Substitution[] candidates) =>
        new("X", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.High, candidates.FirstOrDefault(), Alternatives: candidates, CanonicalName: canonical);

    private static Substitution Sub(string to, bool labelCheck = false, string? key = null) =>
        new("x", to, CookingContext.Any, SubstitutionQuality.Equivalent, "")
        {
            LabelCheck = labelCheck,
            Fixes = key is null ? null : new SubstitutionFixes(false, true, FoodTraits.None, key),
        };

    [Fact]
    public void CountedLine_HasGramsAndValuesForTheWholeRecipe()
    {
        var result = Calculator.Calculate([new("kartoffel", 800, "g")], []);
        var line = Assert.Single(result.Lines);
        Assert.Equal(0, line.Index);
        Assert.Equal(800m, line.Grams);
        Assert.Equal(560m, line.Values.EnergyKcal);
        Assert.Equal(16.0m, line.Values.Protein);
        Assert.Null(line.Flag);
        Assert.Null(line.Swaps);
        Assert.Equal(1m, result.Coverage);
    }

    [Fact]
    public void UnknownFoodOrUnit_IsNotCounted_AndLowersCoverage()
    {
        var result = Calculator.Calculate(
            [new("kartoffel", 800, "g"), new("drachenfrucht", 1, null), new("sahne", 1, "Tasse")], []);
        Assert.Equal([1, 2], result.Skipped);
        Assert.Equal(0.33m, result.Coverage);
    }

    [Fact]
    public void PinchPepperWaterAndSaltWithoutAmount_AreNegligible_AndKeepCoverage()
    {
        var result = Calculator.Calculate(
            [new("kartoffel", 800, "g"), new("salz", null, null), new("pfeffer", 1, "TL"),
             new("wasser", 500, "ml"), new("zucker", 1, "Prise")], []);
        Assert.Equal([1, 2, 3, 4], result.Negligible);
        Assert.Empty(result.Skipped);
        Assert.Equal(1m, result.Coverage);
    }

    [Fact]
    public void SaltWithAnAmount_IsCounted()
    {
        var line = Assert.Single(Calculator.Calculate([new("salz", 1, "TL")], []).Lines);
        Assert.Equal(6m, line.Values.Salt);
    }

    [Fact]
    public void OnlyNegligibleLines_GiveCoverageZero() =>
        Assert.Equal(0m, Calculator.Calculate([new("wasser", 1, "l")], []).Coverage);

    [Fact]
    public void FlaggedLine_NamesItsFlag_AndHasOneVectorPerCandidate()
    {
        var flags = new[]
        {
            Flag("sahne", Sub("Laktosefreie Sahne"), Sub("Kokosmilch (vollfett)"), Sub("Sahne", labelCheck: true), Sub("Hafer-Kochcreme")),
        };
        var result = Calculator.Calculate([new("kartoffel", 800, "g"), new("sahne", 200, "ml")], flags);

        var cream = result.Lines[1];
        Assert.Equal(0, cream.Flag);
        var swaps = cream.Swaps!;
        Assert.Equal(4, swaps.Count);
        Assert.Equal(cream.Values, swaps[0]); // lactose-free: same values as the normal product
        Assert.Equal(394m, swaps[1]!.EnergyKcal); // coconut milk at the same 200 g
        Assert.Equal(cream.Values, swaps[2]); // check the label: same food
        Assert.Null(swaps[3]); // no food for the substitute: not counted for that candidate
    }

    [Fact]
    public void SubstituteKey_FromTheKnowledgeBase_Wins()
    {
        var flags = new[] { Flag("milch", Sub("Pflanzendrink nach Wahl", key: "haferdrink")) };
        var line = Assert.Single(Calculator.Calculate([new("milch", 100, "ml")], flags).Lines);
        Assert.Equal(45m * 1.03m, line.Swaps![0]!.EnergyKcal);
    }

    [Fact]
    public void Substitute_UsesItsOwnDensity_ForAVolumeAmount()
    {
        // 100 ml cream = 100 g; 100 ml oat drink = 103 g (density 1.03).
        var flags = new[] { Flag("sahne", Sub("Haferdrink")) };
        var line = Assert.Single(Calculator.Calculate([new("sahne", 100, "ml")], flags).Lines);
        Assert.Equal(100m, line.Grams);
        Assert.Equal(45m * 1.03m, line.Swaps![0]!.EnergyKcal);
    }

    [Fact]
    public void Flags_GoToTheNextLineWithTheirName_InOrder()
    {
        var flags = new[] { Flag("butter"), Flag("butter") };
        var result = Calculator.Calculate(
            [new("butter", 10, "g"), new("kartoffel", 100, "g"), new("butter", 20, "g")], flags);
        Assert.Equal(0, result.Lines[0].Flag);
        Assert.Null(result.Lines[1].Flag);
        Assert.Equal(1, result.Lines[2].Flag);
    }

    [Fact]
    public void FlagOnANotCountedLine_IsSkipped_WithoutSwaps()
    {
        var result = Calculator.Calculate([new("sahne", 1, "Tasse")], [Flag("sahne", Sub("Laktosefreie Sahne"))]);
        Assert.Empty(result.Lines);
        Assert.Equal([0], result.Skipped);
    }

    [Fact]
    public void SameInput_SameResult()
    {
        NutritionInputLine[] lines = [new("kartoffel", 800, "g"), new("butter", 1, "EL")];
        Assert.Equal(
            Calculator.Calculate(lines, []).Lines.Select(l => l.Values),
            Calculator.Calculate(lines, []).Lines.Select(l => l.Values));
    }

    [Theory]
    [InlineData("4 Blätter Sahne", null)]
    [InlineData("3 kleine Streifen Kartoffel", null)]
    [InlineData("2 Paar Kartoffeln", null)]
    public void PartOfAFood_IsNotCountedAsWholePieces(string raw, string? unit)
    {
        Assert.Equal([0], Calculator.Calculate([new("kartoffel", 4, unit, raw)], []).Skipped);
        Assert.Empty(Calculator.Calculate([new("kartoffel", 4, unit, "4 Kartoffeln, in Streifen")], []).Skipped);
    }

    [Theory]
    [InlineData(1, "l", "1 l Rapsöl zum Ausbacken", false)]
    [InlineData(500, "ml", "500 ml Öl zum Braten und Frittieren", false)]
    [InlineData(2, "EL", "2 EL Rapsöl zum Ausbacken", true)]
    [InlineData(500, "ml", "500 ml Rapsöl", true)]
    public void FryingBath_IsNotCounted_ASpoonForThePanIs(int amount, string unit, string raw, bool counted) =>
        Assert.Equal(counted ? 1 : 0, Calculator.Calculate([new("rapsöl", amount, unit, raw)], []).Lines.Count);

    [Fact]
    public void PortionOfAFlaggedLine_ConvertsTheSubstituteTheSameWay()
    {
        var flags = new[] { Flag("halbe kartoffeln", Sub("Kartoffel")) };
        var line = Assert.Single(Calculator.Calculate([new("halbe kartoffeln", 4, null, "4 halbe Kartoffeln")], flags).Lines);
        Assert.Equal(300m, line.Grams);
        Assert.Equal(line.Values, line.Swaps![0]);
    }

    private static readonly NutritionCalculator AllFoods = new(TestNutrition.AllFoods);

    /// <summary>Every food of this table has 1 kcal per 100 g, so the energy tells the grams that were counted.</summary>
    private static decimal SwapGrams(NutritionInputLine line, Substitution substitute) =>
        Assert.Single(AllFoods.Calculate([line], [Flag(line.CanonicalName, substitute)]).Lines).Swaps![0]!.EnergyKcal * 100m;

    [Fact]
    public void Substitute_CountsWithItsRatio()
    {
        Assert.Equal(200m, SwapGrams(new("hackfleisch", 500, "g"), Sub("Rote Linsen") with { Ratio = 0.4 }));
        // Half a spoon of starch by its own density, not half the weight of the flour.
        var starch = TestNutrition.AllFoods.Match("speisestärke")!;
        Assert.Equal(7.5m * starch.Density, SwapGrams(new("mehl", 1, "EL"), Sub("Speisestärke") with { Ratio = 0.5 }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Stück")]
    public void Substitute_CountsInItsOwnUnit(string? unit)
    {
        var linseed = Sub("Leinsamen") with { Units = [new UnitSwap(["Stück"], 1, 1, "EL")] };
        Assert.Equal(3 * 15 * 0.65m, SwapGrams(new("ei", 3, unit), linseed));
    }

    [Fact]
    public void Substitute_InAUnitNobodyCanConvert_IsNotCounted()
    {
        var swap = Sub("Kartoffel") with { Units = [new UnitSwap(["Stück"], 1, 1, "Tasse")] };
        Assert.Null(Assert.Single(AllFoods.Calculate([new("ei", 3, null)], [Flag("ei", swap)]).Lines).Swaps![0]);
    }

    [Theory]
    [InlineData("weißwein", 3, "EL", 45)] // ready broth, not three spoons of powder
    [InlineData("weißwein", 5, "EL", 75)]
    [InlineData("hühnerbrühe", 2, "TL", 8)] // powder for powder
    [InlineData("hühnerbrühe", 2, "Würfel", 20)]
    public void BrothAsASubstitute_IsPowderOnlyForPowder(string original, int amount, string unit, int grams) =>
        Assert.Equal(grams, SwapGrams(new(original, amount, unit), Sub("Gemüsebrühe")));
}
