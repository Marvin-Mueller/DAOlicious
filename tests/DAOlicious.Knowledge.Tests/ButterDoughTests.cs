using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Ready doughs with butter (backlog lactose-butter-doughs): a butter dough carries milk and a
/// low lactose load like butter itself, and has a vegan dough as swap; shortcrust and Swiss
/// "Kuchenteig" are sold with butter or vegetable fat, so they keep milk as "depends on the
/// product" but still carry the low load. Plain puff pastry stays without a lactose load.
/// </summary>
public class ButterDoughTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("butterblätterteig", "1 Butterblätterteig, rechteckig ausgewallt")]
    [InlineData("butter-blätterteig", "1 Rolle Butter-Blätterteig")]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter")]
    [InlineData("butterkuchenteig", "1 Butterkuchenteig, rund ausgewallt")]
    [InlineData("kuchenteig mit butter", "1 Kuchenteig mit Butter")]
    [InlineData("butter-mürbeteig", "300 g Butter-Mürbeteig")]
    public void ButterDough_ContainsMilkWithLowLactose(string canonical, string raw)
    {
        var load = Kb.LookupProfile(canonical, raw)!;

        Assert.True(load.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.Low, load.Lactose.Load);
    }

    [Theory]
    [InlineData("mürbeteig", "1 Mürbeteig")]
    [InlineData("kuchenteig", "1 Kuchenteig, rund ausgewallt")]
    public void PlainShortcrust_MayHoldMilkWithLowLactose(string canonical, string raw)
    {
        var load = Kb.LookupProfile(canonical, raw)!;

        Assert.False(load.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(load.MayContain.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.Low, load.Lactose.Load);
    }

    [Fact]
    public void PlainPuffPastry_HasNoLactoseLoad()
    {
        var load = Kb.LookupProfile("blätterteig", "1 Rolle Blätterteig")!;

        Assert.True(load.MayContain.HasFlag(FoodTraits.Milk));
        Assert.NotEqual(LactoseLoad.Low, load.Lactose.Load);
    }

    [Theory]
    [InlineData("Butterblätterteig", "butterblätterteig", "Veganer Blätterteig")]
    [InlineData("Butterkuchenteig", "butterkuchenteig", "Veganer Kuchenteig")]
    [InlineData("Butter-Mürbeteig", "butter-mürbeteig", "Veganer Mürbeteig")]
    [InlineData("Butter-Blätterteig", "butter-blätterteig", "Veganer Blätterteig")]
    [InlineData("Butter Kuchenteig", "butter kuchenteig", "Veganer Kuchenteig")]
    public void MilkAvoider_GetsTheVeganDough(string ingredient, string canonical, string expected)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Milk };
        var line = new RecipeIngredient("1 " + ingredient, canonical, null, StructuralRole.Supporting, CookingContext.Baking);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        var swap = VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings]);
        Assert.Equal(expected, swap?.ToDisplay);
        Assert.Equal(FoodTraits.None, swap!.Remaining!.AnyTraits & FoodTraits.Milk);
        Assert.Equal(LactoseLoad.None, swap.Remaining.Lactose);
        Assert.True(swap.Remaining.Contains.HasFlag(FoodTraits.Gluten));
    }
}
