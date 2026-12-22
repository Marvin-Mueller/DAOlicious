namespace DAOlicious.Domain.Tests;

/// <summary>
/// Cooked instead of raw (docs/features/pollen-food-fit.md point 6): the cooked form of the same food solves a
/// raw, heat-labile line only for people who take that pollen kind cooked.
/// </summary>
public sealed class CookedSwapTests
{
    private const FoodTraits AppleTraits = FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods;

    private static readonly IntoleranceSettings Birch =
        new(false, false, true) { Avoid = FoodTraits.BirchPollenFoods };

    private static readonly IntoleranceSettings BirchCooked = Birch with { CookedFine = FoodTraits.BirchPollenFoods };

    private static readonly Substitution Stewed =
        new("apfel", "Gedünsteter Apfel", CookingContext.Any, SubstitutionQuality.Noticeable, "Dünsten.")
        {
            Cooks = true,
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, AppleTraits, FoodTraits.None),
        };

    private static FlaggedIngredient RawApple(FoodTraits labile = FoodTraits.BirchPollenFoods) =>
        new("Apfel", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, Stewed, Contains: AppleTraits, Alternatives: [Stewed],
            CanonicalName: "apfel", Heat: HeatState.Unknown, HeatLabile: labile);

    [Fact]
    public void CookedSwap_MakesARawLineYellow_WithCookedFine()
    {
        var result = VerdictRule.Evaluate([RawApple()], BirchCooked);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Same(Stewed, VerdictRule.ChooseSubstitution(RawApple(), [BirchCooked]));
    }

    [Fact]
    public void CookedSwap_DoesNotHelp_WithoutCookedFine()
    {
        Assert.Null(VerdictRule.ChooseSubstitution(RawApple(), [Birch]));
        Assert.False(PartialSubstitution.IsFineFor(Stewed, RawApple(), Birch));
    }

    [Fact]
    public void CookedSwap_DoesNotHelp_ForAHeatStableLine()
    {
        Assert.Null(VerdictRule.ChooseSubstitution(RawApple(labile: FoodTraits.None), [BirchCooked]));
    }

    [Fact]
    public void CookedSwap_KeepsTheOtherTraits()
    {
        var fructose = BirchCooked with { Avoid = FoodTraits.BirchPollenFoods | FoodTraits.Fructose };

        Assert.Null(VerdictRule.ChooseSubstitution(RawApple(), [fructose]));
        Assert.Equal(AppleTraits & ~FoodTraits.BirchPollenFoods, TraitHeatRule.RemainingFor(Stewed, RawApple(), fructose)!.Contains);
    }

    [Fact]
    public void CookedSwap_InAGroup_HelpsOnlyThoseWhoTakeItCooked()
    {
        Assert.Null(VerdictRule.ChooseSubstitution(RawApple(), [BirchCooked, Birch]));
        Assert.True(PartialSubstitution.IsFineFor(Stewed, RawApple(), BirchCooked));
    }

    [Fact]
    public void OtherSwaps_AreNotLiftedByCooking()
    {
        var other = Stewed with { Cooks = false };

        Assert.Equal(other.Remaining, TraitHeatRule.RemainingFor(other, RawApple(), BirchCooked));
    }

    [Fact]
    public void CookedSwap_KeepsTheSmallAmountLift_OfTheLine()
    {
        var small = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small, [FoodTraits.Sorbitol] = DoseClass.Small };
        var person = BirchCooked with
        {
            Avoid = FoodTraits.BirchPollenFoods | FoodTraits.Fructose | FoodTraits.Sorbitol,
            SmallAmountsFine = FoodTraits.Fructose | FoodTraits.Sorbitol,
        };
        var line = RawApple() with { Doses = small };

        Assert.Same(Stewed, VerdictRule.ChooseSubstitution(line, [person]));
        Assert.True(PartialSubstitution.IsFineFor(Stewed, line, person));
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([line], person).Verdict);
    }

    [Fact]
    public void CookedSwap_DoesNotHelp_WhoDoesNotTolerateTheFood()
    {
        var person = BirchCooked with { NotTolerated = ["apfel"] };

        Assert.False(PartialSubstitution.IsFineFor(Stewed, RawApple(), person));
    }

    [Fact]
    public void CookedSwap_StillLeavesAProblem_ForAFoodThePersonDoesNotTolerate()
    {
        Assert.False(TraitHeatRule.LeavesProblem(Stewed, RawApple(), BirchCooked));
        Assert.True(TraitHeatRule.LeavesProblem(Stewed, RawApple(), BirchCooked with { NotTolerated = ["Apfel"] }));
    }
}
