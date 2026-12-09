namespace DAOlicious.Domain.Tests;

/// <summary>
/// Mammal meat (alpha-gal, red meat allergy after a tick bite): a kind of meat with pork below
/// it, so poultry and fish stay fine while beef, pork and gelatine count (<see cref="MeatKinds"/>).
/// </summary>
public class MammalMeatTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoMammalMeat = Nothing with { Avoid = FoodTraits.MammalMeat };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void Normalize_PorkIsMammalMeat_AndMammalMeatIsMeat()
    {
        Assert.Equal(
            (FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork, FoodTraits.None),
            MeatKinds.Normalize(FoodTraits.Meat | FoodTraits.Pork, FoodTraits.None, namesSpecies: false));
        Assert.Equal(
            (FoodTraits.Meat | FoodTraits.MammalMeat, FoodTraits.None),
            MeatKinds.Normalize(FoodTraits.MammalMeat, FoodTraits.None, namesSpecies: true));
    }

    [Fact]
    public void Normalize_MeatWithoutSpecies_MayBeMammalMeat()
    {
        var (contains, may) = MeatKinds.Normalize(FoodTraits.Meat, FoodTraits.Pork, namesSpecies: false);
        Assert.Equal(FoodTraits.Meat, contains);
        Assert.Equal(FoodTraits.Pork | FoodTraits.MammalMeat, may);

        var (_, stock) = MeatKinds.Normalize(FoodTraits.None, FoodTraits.Meat | FoodTraits.Celery, namesSpecies: false);
        Assert.True(stock.HasFlag(FoodTraits.MammalMeat));
    }

    [Fact]
    public void Normalize_MayBeMammalMeat_MayBeMeat() =>
        Assert.Equal(
            (FoodTraits.Gluten, FoodTraits.Meat | FoodTraits.MammalMeat),
            MeatKinds.Normalize(FoodTraits.Gluten, FoodTraits.MammalMeat, namesSpecies: false));

    [Fact]
    public void Normalize_PoultrySpecies_StaysPlainMeat()
    {
        Assert.Equal((FoodTraits.Meat, FoodTraits.None), MeatKinds.Normalize(FoodTraits.Meat, FoodTraits.None, namesSpecies: true));
        Assert.Equal((FoodTraits.Fish, FoodTraits.None), MeatKinds.Normalize(FoodTraits.Fish, FoodTraits.None, namesSpecies: false));
    }

    [Fact]
    public void WithKinds_MeatFreeFixesEveryKind_PoultryFixesPork()
    {
        Assert.Equal(FoodTraits.Meat | MeatKinds.All, MeatKinds.WithKinds(FoodTraits.Meat));
        Assert.Equal(MeatKinds.All, MeatKinds.WithKinds(FoodTraits.MammalMeat));
        Assert.Equal(FoodTraits.Pork, MeatKinds.WithKinds(FoodTraits.Pork));
    }

    [Fact]
    public void NoMammalMeat_BeefRed_ChickenGreen_MinceDependsOnTheProduct()
    {
        var beef = Flag("Rindfleisch", FoodTraits.Meat | FoodTraits.MammalMeat);
        var chicken = Flag("Hähnchenbrust", FoodTraits.Meat);
        var mince = Flag("Hackfleisch", FoodTraits.Meat, FoodTraits.MammalMeat | FoodTraits.Pork);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([beef], NoMammalMeat).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([chicken], NoMammalMeat).Verdict);
        Assert.Equal(FoodTraits.MammalMeat, VerdictRule.ConcernsFor(mince.Load, [NoMammalMeat]).UncertainTraits);
    }

    [Fact]
    public void Card_NamesMammalMeat_AsAnAllergy_AndAsksAboutStock()
    {
        var items = AllergyCard.Compose([NoMammalMeat]);

        Assert.Contains(items, i => i.Kind == CardItemKind.Avoid && i.Key == AllergyCard.TraitKey(FoodTraits.MammalMeat));
        Assert.Contains(items, i => i.Key == AllergyCard.AskStock);
        Assert.True(AllergyCard.IsMedical(NoMammalMeat));
    }

    [Theory]
    [InlineData(FoodTraits.None, FoodTraits.Meat)]
    [InlineData(FoodTraits.MammalMeat, FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData(FoodTraits.MammalMeat | FoodTraits.Pork, FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork)]
    public void Settle_TakesTheTitleSpecies_AndLeavesNoKindOpen(FoodTraits species, FoodTraits expected)
    {
        var (contains, may) = MeatKinds.Settle(
            FoodTraits.Meat, FoodTraits.MammalMeat | FoodTraits.Pork | FoodTraits.Gluten, species);

        Assert.Equal(expected, contains);
        Assert.Equal(FoodTraits.Gluten, may);
    }
}
