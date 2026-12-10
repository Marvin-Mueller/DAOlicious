namespace DAOlicious.Domain.Tests;

/// <summary>"Cooked is fine" for pollen traits (ADR 0071): a heated, heat-labile line drops out only for people who marked it.</summary>
public sealed class CookedFineTests
{
    private static readonly IntoleranceSettings Birch =
        new(false, false, true) { Avoid = FoodTraits.BirchPollenFoods };

    private static readonly IntoleranceSettings BirchCooked = Birch with { CookedFine = FoodTraits.BirchPollenFoods };

    private static FlaggedIngredient Apple(HeatState heat, FoodTraits labile = FoodTraits.BirchPollenFoods) =>
        new("Apfel", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, Contains: FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods,
            CanonicalName: "apfel", Heat: heat, HeatLabile: labile);

    [Fact]
    public void HeatedLabileLine_IsGreen_WithCookedFine()
    {
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Apple(HeatState.Heated)], BirchCooked).Verdict);
        Assert.True(VerdictRule.IsLiftedByCooking(Apple(HeatState.Heated), [BirchCooked]));
    }

    [Fact]
    public void HeatedLine_StillCounts_WithoutCookedFine()
    {
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Apple(HeatState.Heated)], Birch).Verdict);
        Assert.False(VerdictRule.IsLiftedByCooking(Apple(HeatState.Heated), [Birch]));
    }

    [Theory]
    [InlineData(HeatState.Raw)]
    [InlineData(HeatState.Unknown)]
    public void RawOrUnknownLine_AlwaysCounts(HeatState heat) =>
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Apple(heat)], BirchCooked).Verdict);

    [Fact]
    public void HeatStableFood_IsNeverLifted()
    {
        var celery = Apple(HeatState.Heated, labile: FoodTraits.None);

        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([celery], BirchCooked).Verdict);
    }

    [Fact]
    public void Group_CountsTheLine_AsSoonAsOnePersonHasNoCookedFine()
    {
        var flags = new[] { Apple(HeatState.Heated) };

        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate(flags, [BirchCooked, Birch]).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, [BirchCooked, BirchCooked]).Verdict);
    }

    [Fact]
    public void OtherTraitsOfTheLine_StillCount()
    {
        var fructose = BirchCooked with { Avoid = FoodTraits.BirchPollenFoods | FoodTraits.Fructose };

        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Apple(HeatState.Heated)], fructose).Verdict);
    }

    [Fact]
    public void Parent_CoversItsKinds()
    {
        var parent = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.PollenFoods, CookedFine = FoodTraits.PollenFoods };

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Apple(HeatState.Heated)], parent).Verdict);
    }

    [Fact]
    public void CookedFine_ForAnotherKind_LiftsNothing()
    {
        var grass = Birch with { CookedFine = FoodTraits.GrassPollenFoods };

        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Apple(HeatState.Heated)], grass).Verdict);
    }

    [Fact]
    public void CookedFine_NeverLiftsANonPollenTrait()
    {
        var milk = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Milk, CookedFine = FoodTraits.Milk };
        var flag = Apple(HeatState.Heated, labile: FoodTraits.Milk) with { Contains = FoodTraits.Milk };

        Assert.Equal(FoodTraits.None, TraitHeatRule.Lifted(flag, milk));
    }
}
