namespace DAOlicious.Domain.Tests;

/// <summary>Lipid transfer protein allergy: a trait with its nuts, apart from pollen, never lifted by cooking.</summary>
public class LtpFoodTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoLtp = Nothing with { Avoid = FoodTraits.LtpFoods };

    private static FlaggedIngredient Food(FoodTraits contains, HeatState heat = HeatState.Unknown) =>
        new("Pfirsich", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, Contains: contains, CanonicalName: "pfirsich", Heat: heat);

    [Theory]
    [InlineData(FoodTraits.LtpFoods, Verdict.Red)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Hazelnut, Verdict.Red)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Walnut, Verdict.Red)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Almond, Verdict.Red)]
    [InlineData(FoodTraits.Peanut, Verdict.Red)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Cashew, Verdict.Green)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Pistachio, Verdict.Green)]
    [InlineData(FoodTraits.BirchPollenFoods, Verdict.Green)]
    public void DefiningFood_IsRatedForWhoAvoidsLtp(FoodTraits contains, Verdict expected)
    {
        Assert.Equal(expected, VerdictRule.Evaluate([Food(contains)], NoLtp).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Food(contains)], Nothing).Verdict);
    }

    [Fact]
    public void PollenAllergy_DoesNotCoverIt() =>
        Assert.False(TraitFamilies.Expand(FoodTraits.PollenFoods).HasFlag(FoodTraits.LtpFoods));

    [Fact]
    public void CookedIsFine_DoesNotLiftIt()
    {
        var cooked = NoLtp with { CookedFine = FoodTraits.LtpFoods | FoodTraits.PollenFoods };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([Food(FoodTraits.LtpFoods, HeatState.Heated)], cooked).Verdict);
    }

    [Fact]
    public void Card_NamesItAndItsNuts_AndAsksForSeparatePreparation()
    {
        var items = AllergyCard.Compose([NoLtp]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.LtpFoods));
        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.Hazelnut));
        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.Peanut));
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSeparate);
        Assert.True(AllergyCard.IsMedical(NoLtp));
    }
}
