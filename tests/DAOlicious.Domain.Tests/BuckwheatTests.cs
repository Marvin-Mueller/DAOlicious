namespace DAOlicious.Domain.Tests;

/// <summary>
/// Buckwheat as its own trait: gluten-free and no EU label allergen, so "gluten" never covers
/// it, and the kitchen card names it with traces worth asking about.
/// </summary>
public class BuckwheatTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoGluten = Nothing with { Avoid = FoodTraits.Gluten };
    private static readonly IntoleranceSettings NoBuckwheat = Nothing with { Avoid = FoodTraits.Buckwheat };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void Buckwheat_IsNoGlutenFamilyMember()
    {
        Assert.False(TraitFamilies.Expand(FoodTraits.Gluten).HasFlag(FoodTraits.Buckwheat));
        Assert.Equal(FoodTraits.Buckwheat, TraitFamilies.Expand(FoodTraits.Buckwheat));
    }

    [Fact]
    public void NoBuckwheat_BuckwheatFlourIsRed_GlutenFreeForOthers()
    {
        var flour = Flag("Buchweizenmehl", FoodTraits.Buckwheat | FoodTraits.Nickel);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([flour], NoBuckwheat).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([flour], NoGluten).Verdict);
    }

    [Fact]
    public void NoBuckwheat_Galette_DependsOnTheProduct()
    {
        var galette = Flag("Galette", FoodTraits.None, FoodTraits.Buckwheat);
        var concerns = VerdictRule.ConcernsFor(galette.Load, [NoBuckwheat]);

        Assert.Equal(FoodTraits.None, concerns.Traits);
        Assert.Equal(FoodTraits.Buckwheat, concerns.UncertainTraits);
    }

    [Fact]
    public void Card_NamesBuckwheat_AndAsksForSeparatePreparation()
    {
        var items = AllergyCard.Compose([NoBuckwheat]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.Buckwheat));
        Assert.Contains(items, i => i.Kind == CardItemKind.Ask && i.Key == AllergyCard.AskSeparate);
        Assert.True(AllergyCard.IsMedical(NoBuckwheat));
    }
}
