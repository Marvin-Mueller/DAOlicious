namespace DAOlicious.Domain.Tests;

/// <summary>Latex-fruit syndrome as a trait of its own: apart from pollen, never lifted by cooking.</summary>
public class LatexFruitTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoLatexFruits = Nothing with { Avoid = FoodTraits.LatexFruits };

    private static FlaggedIngredient Banana(HeatState heat = HeatState.Unknown) =>
        new("Banane", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, Contains: FoodTraits.LatexFruits, CanonicalName: "banane", Heat: heat);

    [Fact]
    public void PollenAllergy_DoesNotCoverIt() =>
        Assert.False(TraitFamilies.Expand(FoodTraits.PollenFoods).HasFlag(FoodTraits.LatexFruits));

    [Fact]
    public void DefiningBanana_IsRedOnlyForWhoAvoidsIt()
    {
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([Banana()], NoLatexFruits).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Banana()], Nothing).Verdict);
    }

    [Fact]
    public void CookedIsFine_DoesNotLiftIt()
    {
        var cooked = NoLatexFruits with { CookedFine = FoodTraits.LatexFruits | FoodTraits.PollenFoods };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([Banana(HeatState.Heated)], cooked).Verdict);
    }

    [Fact]
    public void Card_NamesIt_AndAsksForSeparatePreparation()
    {
        var items = AllergyCard.Compose([NoLatexFruits]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.LatexFruits));
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSeparate);
        Assert.True(AllergyCard.IsMedical(NoLatexFruits));
    }
}
