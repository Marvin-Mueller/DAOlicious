namespace DAOlicious.Domain.Tests;

/// <summary>
/// Scanned products heated when they are made (ADR 0032 with ADR 0071): the ingest stores
/// apple sauce's apple line as heated, so the scan answer is Green for someone who takes birch
/// foods cooked and stays Red for a strict person; a raw (unknown) apple stays Red for both.
/// </summary>
public sealed class ProductCookedFineTests
{
    private static readonly IntoleranceSettings Birch = new(false, false, true) { Avoid = FoodTraits.BirchPollenFoods };
    private static readonly IntoleranceSettings BirchCooked = Birch with { CookedFine = FoodTraits.BirchPollenFoods };

    private static FlaggedIngredient Apple(HeatState heat) =>
        new("Apfel", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, Contains: FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods,
            CanonicalName: "apfel", Heat: heat, HeatLabile: FoodTraits.BirchPollenFoods);

    private static ProductFacts AppleSauce(HeatState heat) =>
        new(ProductState.Ok, [new("Äpfel", "apfel", false), new("Zucker", "zucker", false)], [Apple(heat)], [], FoodTraits.None);

    [Fact]
    public void HeatedProduct_IsGreen_ForSomeoneWhoTakesItCooked()
    {
        var answer = ProductAnswer.For(AppleSauce(HeatState.Heated), [BirchCooked]);

        Assert.Equal(Verdict.Green, answer.Verdict);
        Assert.Empty(answer.Problems);
    }

    [Fact]
    public void HeatedProduct_StaysRed_WithoutTheSwitch_AndInAGroupWithAStrictPerson()
    {
        Assert.Equal(Verdict.Red, ProductAnswer.For(AppleSauce(HeatState.Heated), [Birch]).Verdict);
        Assert.Equal(Verdict.Red, ProductAnswer.For(AppleSauce(HeatState.Heated), [BirchCooked, Birch]).Verdict);
    }

    [Fact]
    public void UnknownHeat_StaysRed_EvenWithTheSwitch()
    {
        var answer = ProductAnswer.For(AppleSauce(HeatState.Unknown), [BirchCooked]);

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Equal("Apfel", Assert.Single(answer.Problems).DisplayName);
    }
}
