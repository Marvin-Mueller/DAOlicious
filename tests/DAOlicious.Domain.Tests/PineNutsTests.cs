namespace DAOlicious.Domain.Tests;

/// <summary>
/// Pine nuts as their own trait: seeds, not one of the EU tree nuts, so "nuts" and pine nuts
/// never cover each other, and the kitchen card names them on their own.
/// </summary>
public class PineNutsTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoNuts = Nothing with { Avoid = FoodTraits.TreeNuts };
    private static readonly IntoleranceSettings NoPineNuts = Nothing with { Avoid = FoodTraits.PineNuts };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void PineNuts_AreNoTreeNut()
    {
        Assert.False(TreeNutKinds.All.HasFlag(FoodTraits.PineNuts));
        Assert.False(TraitFamilies.Expand(FoodTraits.TreeNuts).HasFlag(FoodTraits.PineNuts));
        Assert.Equal(FoodTraits.PineNuts, TraitFamilies.Expand(FoodTraits.PineNuts));
    }

    [Fact]
    public void NoPineNuts_PineNutsAreRed_AlmondsGreen()
    {
        var pineNuts = Flag("Pinienkerne", FoodTraits.PineNuts);
        var almonds = Flag("Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([pineNuts], NoPineNuts).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([almonds], NoPineNuts).Verdict);
    }

    [Fact]
    public void NoNuts_PineNutsStayGreen()
    {
        var pineNuts = Flag("Pinienkerne", FoodTraits.PineNuts);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([pineNuts], NoNuts).Verdict);
    }

    [Fact]
    public void NoPineNuts_Pesto_DependsOnTheProduct()
    {
        var pesto = Flag("Pesto", FoodTraits.None, FoodTraits.PineNuts | FoodTraits.TreeNuts | FoodTraits.Milk);
        var concerns = VerdictRule.ConcernsFor(pesto.Load, [NoPineNuts]);

        Assert.Equal(FoodTraits.None, concerns.Traits);
        Assert.Equal(FoodTraits.PineNuts, concerns.UncertainTraits);
    }

    [Fact]
    public void Card_NamesPineNuts_AndAsksAboutSauceAndSeparatePreparation()
    {
        var items = AllergyCard.Compose([NoPineNuts]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.PineNuts));
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSauce);
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSeparate);
        Assert.True(AllergyCard.IsMedical(NoPineNuts));
    }
}
