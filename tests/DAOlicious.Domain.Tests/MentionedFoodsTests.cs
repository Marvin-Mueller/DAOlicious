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
    [InlineData(MentionKind.Part)]
    [InlineData(MentionKind.Kind)]
    public void ALineWithTheSameLoad_ExplainsIt_OneThatOnlySoundsAlikeDoesNot(MentionKind kind)
    {
        Assert.True(MentionedFoods.IsExplained(Nuts, [Walnuts], kind));
        Assert.False(MentionedFoods.IsExplained(Nuts, [Nutmeg], kind));
    }

    /// <summary>The flour gets a substitute, the spaghetti of the step would stay.</summary>
    [Fact]
    public void AFood_IsOnlyExplainedByItself_NotByAnotherWithTheSameTrait()
    {
        var spaghetti = Food("spaghetti", FoodTraits.Gluten);

        Assert.False(MentionedFoods.IsExplained(spaghetti, [Food("mehl", FoodTraits.Gluten)], MentionKind.Food));
        Assert.True(MentionedFoods.IsExplained(spaghetti, [Food("Spaghetti", FoodTraits.Gluten)], MentionKind.Food));
        Assert.False(MentionedFoods.IsExplained(spaghetti, [Food("spaghetti", FoodTraits.Gluten) with { Via = "eigen-1" }], MentionKind.Food));
    }

    [Fact]
    public void APart_MayBeMadeOfSeveralLines()
    {
        var pesto = Food("pesto", FoodTraits.TreeNuts | FoodTraits.Gluten);
        FlaggedIngredient[] lines = [Walnuts, Food("mehl", FoodTraits.Gluten)];

        Assert.True(MentionedFoods.IsExplained(pesto, lines, MentionKind.Part));
        Assert.False(MentionedFoods.IsExplained(pesto, [Walnuts], MentionKind.Part));
    }

    [Fact]
    public void AKind_OnlyMeansTheLinesItCanMean()
    {
        var fish = Food("fisch", FoodTraits.Fish);
        FlaggedIngredient[] lines = [Food("fischsauce", FoodTraits.Fish), Food("seeteufel", FoodTraits.Fish)];

        Assert.True(MentionedFoods.IsExplained(fish, lines, MentionKind.Kind, ["seeteufel"]));
        Assert.False(MentionedFoods.IsExplained(fish, lines, MentionKind.Kind, []));
    }

    [Fact]
    public void ASmallAmountOrACookedLine_DoesNotStandForMoreOrForTheRawFood()
    {
        var some = Food("sirup", FoodTraits.ExcessFructose);
        var little = some with { Doses = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.ExcessFructose] = DoseClass.Small } };
        var raw = Food("kompott", FoodTraits.BirchPollenFoods) with { HeatLabile = FoodTraits.BirchPollenFoods, Heat = HeatState.Raw };
        var cooked = raw with { Heat = HeatState.Heated };

        Assert.False(MentionedFoods.IsExplained(some, [little], MentionKind.Part));
        Assert.True(MentionedFoods.IsExplained(little, [some], MentionKind.Part));
        Assert.False(MentionedFoods.IsExplained(raw, [cooked], MentionKind.Part));
        Assert.True(MentionedFoods.IsExplained(cooked, [raw], MentionKind.Part));
        // "The onions" are the few of the list, not more of them.
        Assert.True(MentionedFoods.IsExplained(some, [little], MentionKind.Kind));
    }

    [Fact]
    public void WhatIsFineWhenFresh_DoesNotStandForWhatIsNever()
    {
        var uncertain = Food("spinat", histamine: ToleranceClass.Uncertain);
        var fresh = uncertain with { FreshnessDependent = true };

        Assert.False(MentionedFoods.IsExplained(uncertain, [fresh], MentionKind.Part));
        Assert.True(MentionedFoods.IsExplained(fresh, [uncertain], MentionKind.Part));
        Assert.True(MentionedFoods.IsExplained(uncertain, [fresh with { HistamineClass = ToleranceClass.Avoid }], MentionKind.Part));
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
