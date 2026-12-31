namespace DAOlicious.Domain.Tests;

/// <summary>Which foods of the steps and the title the ingredient lines already explain (ADR 0097).</summary>
public sealed class MentionedFoodsTests
{
    private static FlaggedIngredient Food(
        string name, FoodTraits contains = FoodTraits.None, FoodTraits may = FoodTraits.None,
        ToleranceClass histamine = ToleranceClass.WellTolerated, LactoseLoad lactose = LactoseLoad.None) =>
        new(name, StructuralRole.Supporting, histamine, HistamineMechanisms.None, false, lactose, null,
            Contains: contains, MayContain: may, CanonicalName: name);

    private static readonly FlaggedIngredient Walnuts = Food("baumnüsse", FoodTraits.TreeNuts);
    private static readonly FlaggedIngredient Nutmeg = Food("muskatnuss");
    private static readonly FlaggedIngredient Nuts = Food("nüsse", FoodTraits.TreeNuts);

    [Theory]
    [InlineData(MentionKind.Food)]
    [InlineData(MentionKind.Part)]
    [InlineData(MentionKind.Kind)]
    public void ALineWithTheSameLoad_ExplainsIt_OneThatOnlySoundsAlikeDoesNot(MentionKind kind)
    {
        Assert.True(MentionedFoods.IsExplained(Nuts, [Walnuts], kind));
        Assert.False(MentionedFoods.IsExplained(Nuts, [Nutmeg], kind));
    }

    [Fact]
    public void AFood_NeedsOneLineOfItsOwn_APartMayBeMadeOfSeveral()
    {
        var pesto = Food("pesto", FoodTraits.TreeNuts | FoodTraits.Gluten);
        FlaggedIngredient[] lines = [Walnuts, Food("mehl", FoodTraits.Gluten)];

        Assert.False(MentionedFoods.IsExplained(pesto, lines, MentionKind.Food));
        Assert.True(MentionedFoods.IsExplained(pesto, lines, MentionKind.Part));
    }

    [Fact]
    public void AMilkProduct_StandsForNoOther()
    {
        var butter = Food("butter", FoodTraits.Milk, lactose: LactoseLoad.Low);
        var cream = Food("rahm", FoodTraits.Milk, lactose: LactoseLoad.High);

        Assert.False(MentionedFoods.IsExplained(butter, [cream], MentionKind.Food));
    }

    [Fact]
    public void WhatOtherSortsMayHold_CountsForAPartNotForAKind()
    {
        var mince = Food("hackfleisch", FoodTraits.Meat, may: FoodTraits.Pork);
        var beef = Food("rindshackfleisch", FoodTraits.Meat);

        Assert.True(MentionedFoods.IsExplained(mince, [beef], MentionKind.Kind));
        Assert.False(MentionedFoods.IsExplained(mince, [beef], MentionKind.Part));
    }

    [Fact]
    public void AWorseHistamineClassOrMoreLactose_IsNotExplained()
    {
        Assert.False(MentionedFoods.IsExplained(Food("salami", histamine: ToleranceClass.Avoid), [Nutmeg], MentionKind.Kind));
        Assert.False(MentionedFoods.IsExplained(Food("milch", lactose: LactoseLoad.High), [Nutmeg], MentionKind.Kind));
    }

    [Fact]
    public void AFoodWithoutAnyLoad_IsNotWorthAFlag()
    {
        Assert.False(MentionedFoods.HasLoad(Nutmeg));
        Assert.True(MentionedFoods.HasLoad(Walnuts));
    }

    [Fact]
    public void ATitle_OnlySaysWhatMayBeIn()
    {
        var stored = MentionedFoods.OnlyPossible(Walnuts);

        Assert.Equal(FoodTraits.None, stored.Contains);
        Assert.Equal(FoodTraits.TreeNuts, stored.MayContain);
    }
}
