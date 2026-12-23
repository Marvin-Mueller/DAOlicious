namespace DAOlicious.Domain.Tests;

/// <summary>
/// Rye as its own trait: avoiding it leaves wheat alone, gluten without a named grain says nothing
/// about it, and a label that leaves the grain open gets a note.
/// </summary>
public class RyeTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoRye = Nothing with { Avoid = FoodTraits.Rye };
    private static readonly IntoleranceSettings NoGluten = Nothing with { Avoid = FoodTraits.Gluten };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void NoRye_RyeFlourRed_WheatFlourGreen()
    {
        var rye = Flag("Roggenmehl", FoodTraits.Gluten | FoodTraits.Rye);
        var wheat = Flag("Weizenmehl", FoodTraits.Gluten | FoodTraits.Wheat);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([rye], NoRye).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([wheat], NoRye).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([rye], NoGluten).Verdict);
    }

    [Fact]
    public void Bread_DependsOnTheProduct()
    {
        var bread = Flag("Brot", FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.Rye);

        Assert.Equal(FoodTraits.Rye, VerdictRule.ConcernsFor(bread.Load, [NoRye]).UncertainTraits);
    }

    [Theory]
    [InlineData(FoodTraits.Gluten, GlutenGrains.None, true)]
    [InlineData(FoodTraits.Gluten, GlutenGrains.Oats, false)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, GlutenGrains.None, false)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, GlutenGrains.Open, true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Rye, GlutenGrains.Rye, false)]
    [InlineData(FoodTraits.Milk, GlutenGrains.None, false)]
    public void GlutenTraces_MayBeRye_OnlyWhenTheLabelLeavesItOpen(FoodTraits traces, GlutenGrains grains, bool expected)
    {
        Assert.Equal(expected, TraceRule.GlutenMayBeRye(traces, grains, [NoRye]));
        Assert.False(TraceRule.GlutenMayBeRye(traces, grains, [NoGluten]));
    }

    [Fact]
    public void RyeAndOtherCereals_MayBeWheatToo()
    {
        var noWheat = Nothing with { Avoid = FoodTraits.Wheat };
        const FoodTraits traces = FoodTraits.Gluten | FoodTraits.Rye;

        Assert.True(TraceRule.GlutenMayBeWheat(traces, GlutenGrains.Rye | GlutenGrains.Open, [noWheat]));
        Assert.False(TraceRule.GlutenMayBeWheat(traces, GlutenGrains.Rye, [noWheat]));
    }

    [Theory]
    [InlineData(FoodTraits.Gluten, FoodTraits.None, "Haferflocken", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Vollkornbrot", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Lebkuchen", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Paniermehl", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Croutons", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Laugenbrezel", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Weizen-Roggenmehl", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Triticalemehl", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Köttbullar", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Bâtonnets de poisson", true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, "Weizenmehl", false)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Rye, FoodTraits.None, "Roggenmehl", false)]
    [InlineData(FoodTraits.Milk, FoodTraits.None, "Butter", false)]
    public void OldFlag_MayBeRye_WhereItsGlutenLeavesThatOpen(FoodTraits contains, FoodTraits may, string name, bool expected) =>
        Assert.Equal(expected, GrainKinds.OldFlagMayBeRye(contains, may, name));

    [Theory]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, true)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye, false)]
    [InlineData(FoodTraits.Gluten, false)]
    [InlineData(FoodTraits.Milk, false)]
    public void OldTraces_MayBeRye_WhereWheatHidTheOpenGrain(FoodTraits traces, bool expected) =>
        Assert.Equal(expected, GrainKinds.OldTracesMayBeRye(traces));

    [Theory]
    [InlineData(FoodTraits.Rye, FoodTraits.Rye, "avoid.trait.Rye.fine")]
    [InlineData(FoodTraits.Wheat, FoodTraits.Wheat, "avoid.trait.Wheat.fine")]
    [InlineData(FoodTraits.Wheat | FoodTraits.Rye, FoodTraits.Rye, "avoid.trait.Rye.fine-both")]
    [InlineData(FoodTraits.Wheat | FoodTraits.Rye, FoodTraits.Wheat, "avoid.trait.Wheat.fine-both")]
    [InlineData(FoodTraits.Gluten | FoodTraits.Rye, FoodTraits.Rye, null)]
    [InlineData(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.Wheat, null)]
    [InlineData(FoodTraits.Fructans | FoodTraits.Rye, FoodTraits.Rye, null)]
    [InlineData(FoodTraits.Nickel | FoodTraits.Wheat, FoodTraits.Wheat, null)]
    public void Card_CallsNoGrainFine_ThatIsAvoidedToo(FoodTraits avoided, FoodTraits line, string? fine)
    {
        var item = Assert.Single(AllergyCard.Compose([Nothing with { Avoid = avoided }]), i => i.Key == AllergyCard.TraitKey(line));

        Assert.Equal(fine, item.FineKey);
    }

    [Fact]
    public void Card_NamesRye_AndCountsAsMedical()
    {
        Assert.Contains(AllergyCard.Compose([NoRye]), i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.Rye));
        Assert.True(AllergyCard.IsMedical(NoRye));
    }
}
