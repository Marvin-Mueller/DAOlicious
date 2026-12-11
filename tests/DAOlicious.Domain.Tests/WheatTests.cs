namespace DAOlicious.Domain.Tests;

/// <summary>
/// Wheat allergy as its own trait (wheat-allergy): neither gluten nor wheat covers the other,
/// so rye bread stays fine for a wheat allergy and gluten-free wheat starch stays fine for
/// coeliac disease, and the kitchen card names wheat on its own.
/// </summary>
public class WheatTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoWheat = Nothing with { Avoid = FoodTraits.Wheat };
    private static readonly IntoleranceSettings NoGluten = Nothing with { Avoid = FoodTraits.Gluten };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void WheatAndGluten_DoNotCoverEachOther()
    {
        Assert.Equal(FoodTraits.Wheat, TraitFamilies.Expand(FoodTraits.Wheat));
        Assert.Equal(FoodTraits.Gluten, TraitFamilies.Expand(FoodTraits.Gluten));
    }

    [Fact]
    public void NoWheat_WheatFlourRed_RyeFlourGreen()
    {
        var wheatFlour = Flag("Weizenmehl", FoodTraits.Gluten | FoodTraits.Fructans | FoodTraits.Wheat);
        var ryeFlour = Flag("Roggenmehl", FoodTraits.Gluten | FoodTraits.Fructans);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([wheatFlour], NoWheat).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([ryeFlour], NoWheat).Verdict);
    }

    [Fact]
    public void GlutenFreeWheatStarch_RedForWheat_GreenForGluten()
    {
        var starch = Flag("glutenfreie Weizenstärke", FoodTraits.Wheat);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([starch], NoWheat).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([starch], NoGluten).Verdict);
    }

    [Fact]
    public void NoWheat_RyeBread_DependsOnTheProduct()
    {
        var bread = Flag("Roggenbrot", FoodTraits.Gluten | FoodTraits.Fructans, FoodTraits.Wheat);
        var concerns = VerdictRule.ConcernsFor(bread.Load, [NoWheat]);

        Assert.Equal(FoodTraits.None, concerns.Traits);
        Assert.Equal(FoodTraits.Wheat, concerns.UncertainTraits);
    }

    [Fact]
    public void Card_NamesWheat_AndAsksAboutStockSauceAndFryer()
    {
        var items = AllergyCard.Compose([NoWheat]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.Wheat));
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskStock);
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSauce);
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskFryer);
        Assert.True(AllergyCard.IsMedical(NoWheat));
    }
}
