namespace DAOlicious.Domain.Tests;

/// <summary>
/// Pollen food syndrome (ADR 0071, stage 1): birch, grass, mugwort and ragweed under "pollen allergy,
/// kind unknown", and the kinds that follow from celery, hazelnut and peanut.
/// </summary>
public class PollenKindsTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void UnknownKind_AvoidsEveryKind_AndAKindOnlyItself()
    {
        Assert.Equal(PollenKinds.All, TraitFamilies.Expand(FoodTraits.PollenFoods) & PollenKinds.All);
        Assert.Equal(FoodTraits.BirchPollenFoods, TraitFamilies.Expand(FoodTraits.BirchPollenFoods) & PollenKinds.All);
    }

    [Fact]
    public void Verdict_FlagsTheKindForItsPollen_AndNotForAnother()
    {
        var apple = Flag("Apfel", FoodTraits.BirchPollenFoods | FoodTraits.Fructose);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([apple], Nothing with { Avoid = FoodTraits.PollenFoods }).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([apple], Nothing with { Avoid = FoodTraits.BirchPollenFoods }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([apple], Nothing with { Avoid = FoodTraits.GrassPollenFoods }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([apple], Nothing).Verdict);
    }

    [Fact]
    public void Normalize_CeleryHazelnutAndPeanut_BringTheirKinds()
    {
        Assert.Equal(
            (FoodTraits.Celery | FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods, FoodTraits.None),
            PollenKinds.Normalize(FoodTraits.Celery, FoodTraits.None));
        Assert.Equal(
            (FoodTraits.Peanut | FoodTraits.GrassPollenFoods, FoodTraits.None),
            PollenKinds.Normalize(FoodTraits.Peanut, FoodTraits.None));
        Assert.Equal(
            (FoodTraits.None, FoodTraits.Hazelnut | FoodTraits.BirchPollenFoods),
            PollenKinds.Normalize(FoodTraits.None, FoodTraits.Hazelnut));
    }

    [Fact]
    public void Normalize_CertainKind_IsNotAlsoUncertain()
    {
        var (contains, may) = PollenKinds.Normalize(FoodTraits.Celery, FoodTraits.Hazelnut);

        Assert.True(contains.HasFlag(FoodTraits.BirchPollenFoods));
        Assert.Equal(FoodTraits.Hazelnut, may);
    }

    [Fact]
    public void Normalize_OtherTraits_BringNoKind() =>
        Assert.Equal(
            (FoodTraits.Soy | FoodTraits.Almond, FoodTraits.Walnut),
            PollenKinds.Normalize(FoodTraits.Soy | FoodTraits.Almond, FoodTraits.Walnut));
}
