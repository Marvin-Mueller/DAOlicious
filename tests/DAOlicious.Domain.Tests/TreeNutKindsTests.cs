namespace DAOlicious.Domain.Tests;

/// <summary>
/// Single tree nuts under "nuts" (wish 10a): a named nut is nuts too, generic nuts may be any
/// single nut, and a person who avoids only one nut is not bothered by the others.
/// </summary>
public class TreeNutKindsTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoNuts = Nothing with { Avoid = FoodTraits.TreeNuts };
    private static readonly IntoleranceSettings NoHazelnut = Nothing with { Avoid = FoodTraits.Hazelnut };

    private static FlaggedIngredient Flag(string name, FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new(name, StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Fact]
    public void All_HasEightSingleNuts() =>
        Assert.Equal(8, Enum.GetValues<FoodTraits>().Count(t => t != FoodTraits.None && TreeNutKinds.All.HasFlag(t)));

    [Fact]
    public void EveryTrait_IsItsOwnSingleBit()
    {
        // Parallel PRs add traits; two names on one bit would silently merge them.
        var bits = Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None).Select(t => (long)t).ToList();
        Assert.All(bits, b => Assert.True(long.IsPow2(b), $"{(FoodTraits)b} is not a single bit"));
        Assert.Equal(bits.Count, bits.Distinct().Count());
        Assert.Equal(bits.Count, Enum.GetNames<FoodTraits>().Length - 1);
    }

    [Fact]
    public void WithKinds_NutsMeanEveryNut()
    {
        Assert.Equal(FoodTraits.TreeNuts | TreeNutKinds.All, TreeNutKinds.WithKinds(FoodTraits.TreeNuts));
        Assert.Equal(FoodTraits.Almond, TreeNutKinds.WithKinds(FoodTraits.Almond));
    }

    [Fact]
    public void Normalize_SingleNutImpliesNuts()
    {
        var (contains, may) = TreeNutKinds.Normalize(FoodTraits.Almond, FoodTraits.None);
        Assert.Equal(FoodTraits.Almond | FoodTraits.TreeNuts, contains);
        Assert.Equal(FoodTraits.None, may);
    }

    [Fact]
    public void Normalize_UncertainSingleNut_MakesNutsUncertain()
    {
        var (contains, may) = TreeNutKinds.Normalize(FoodTraits.Milk, FoodTraits.Cashew);
        Assert.Equal(FoodTraits.Milk, contains);
        Assert.Equal(FoodTraits.Cashew | FoodTraits.TreeNuts, may);
    }

    [Fact]
    public void Normalize_GenericNuts_MayBeEverySingleNut()
    {
        var (contains, may) = TreeNutKinds.Normalize(FoodTraits.TreeNuts, FoodTraits.Peanut);
        Assert.Equal(FoodTraits.TreeNuts, contains);
        Assert.Equal(TreeNutKinds.All | FoodTraits.Peanut, may);
    }

    [Fact]
    public void Normalize_GenericNuts_KeepsExcludedNutOut()
    {
        var (_, may) = TreeNutKinds.Normalize(FoodTraits.TreeNuts, FoodTraits.None, FoodTraits.Almond);
        Assert.False(may.HasFlag(FoodTraits.Almond));
        Assert.True(may.HasFlag(FoodTraits.Hazelnut));
    }

    [Fact]
    public void Normalize_WithoutNuts_ChangesNothing()
    {
        Assert.Equal((FoodTraits.Gluten, FoodTraits.Egg), TreeNutKinds.Normalize(FoodTraits.Gluten, FoodTraits.Egg));
    }

    [Fact]
    public void NoHazelnut_AlmondIsGreen_HazelnutIsRed()
    {
        var almonds = Flag("Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond);
        var hazelnuts = Flag("Haselnüsse", FoodTraits.TreeNuts | FoodTraits.Hazelnut);

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([almonds], NoHazelnut).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([hazelnuts], NoHazelnut).Verdict);
    }

    [Fact]
    public void NoNuts_StillCatchesEverySingleNut()
    {
        var almonds = Flag("Mandeln", FoodTraits.TreeNuts | FoodTraits.Almond);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([almonds], NoNuts).Verdict);
    }

    [Fact]
    public void NoHazelnut_GenericNuts_DependOnTheProduct()
    {
        var nuts = Flag("Nüsse", FoodTraits.TreeNuts, TreeNutKinds.All);
        var concerns = VerdictRule.ConcernsFor(nuts.Load, [NoHazelnut]);

        Assert.Equal(FoodTraits.None, concerns.Traits);
        Assert.Equal(FoodTraits.Hazelnut, concerns.UncertainTraits);
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([nuts], NoHazelnut).Verdict);
    }
}
