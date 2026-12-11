using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A substitute takes the heat state of its line (ADR 0071): apple sauce for egg in a baked cake
/// counts as cooked, so its birch kind does not count for someone who takes it cooked.
/// </summary>
public class SwapHeatStateTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly IntoleranceSettings EggAndBirch =
        new(false, false, true) { Avoid = FoodTraits.Egg | FoodTraits.BirchPollenFoods };

    private static readonly IntoleranceSettings EggAndBirchCooked = EggAndBirch with { CookedFine = FoodTraits.BirchPollenFoods };

    [Fact]
    public void AppleSauce_OnAHeatedLine_StoresItsBirchKindAsCookedAway() =>
        Assert.Equal(FoodTraits.BirchPollenFoods, AppleSauce(HeatState.Heated).CookedAway);

    [Theory]
    [InlineData(HeatState.Raw)]
    [InlineData(HeatState.Unknown)]
    public void AppleSauce_OnALineNotHeated_StoresNothingCookedAway(HeatState heat) =>
        Assert.Equal(FoodTraits.None, AppleSauce(heat).CookedAway);

    [Fact]
    public void AppleSauce_InABakedCake_FitsSomeoneWhoTakesBirchCooked()
    {
        var flag = EggFlag(HeatState.Heated);
        var swap = Assert.Single(flag.Candidates, IsAppleSauce);

        Assert.False(TraitHeatRule.LeavesProblem(swap, flag, EggAndBirchCooked));
        Assert.Equal(FoodTraits.None, TraitHeatRule.RemainingFor(swap, flag, EggAndBirchCooked)!.AnyTraits & FoodTraits.BirchPollenFoods);
    }

    [Fact]
    public void AppleSauce_InABakedCake_StillCountsForStrictBirch()
    {
        var flag = EggFlag(HeatState.Heated);
        var swap = Assert.Single(flag.Candidates, IsAppleSauce);

        Assert.True(TraitHeatRule.LeavesProblem(swap, flag, EggAndBirch));
    }

    [Fact]
    public void AppleSauce_OnALineNotHeated_CountsEvenWithCookedFine()
    {
        var flag = EggFlag(HeatState.Unknown);
        var swap = Assert.Single(flag.Candidates, IsAppleSauce);

        Assert.True(TraitHeatRule.LeavesProblem(swap, flag, EggAndBirchCooked));
    }

    [Fact]
    public void SwapWithoutPollenKind_StoresNothingCookedAway()
    {
        var flag = EggFlag(HeatState.Heated);

        Assert.All(flag.Candidates.Where(s => !IsAppleSauce(s)), s => Assert.Equal(FoodTraits.None, s.CookedAway));
    }

    private static bool IsAppleSauce(Substitution s) => s.ToDisplay.StartsWith("Apfelmus", StringComparison.Ordinal);

    private static Substitution AppleSauce(HeatState heat) => Assert.Single(EggFlag(heat).Candidates, IsAppleSauce);

    private static FlaggedIngredient EggFlag(HeatState heat) =>
        Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("2 Eier", "ei", null, StructuralRole.Supporting, CookingContext.Baking, heat)]));
}
