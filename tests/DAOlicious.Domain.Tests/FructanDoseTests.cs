namespace DAOlicious.Domain.Tests;

/// <summary>
/// Fructans per serving (wish 8c, ADR 0028): the same rule as fructose, summed per dish,
/// and lifting only the fructans of a line, never its gluten.
/// </summary>
public class FructanDoseTests
{
    private static readonly Dictionary<FoodTraits, decimal> Thresholds = new() { [FoodTraits.Fructans] = 0.15m };

    /// <summary>Wheat flour: 1.3 g fructans per 100 g, a tablespoon is 10 g.</summary>
    private static readonly DoseContent Flour = Content(1.3m, "el", 10m);

    /// <summary>Garlic: 17.4 g fructans per 100 g, a clove is 4 g.</summary>
    private static readonly DoseContent Garlic = Content(17.4m, "zehe", 4m);

    private static readonly IntoleranceSettings FructanAvoider = new(false, false, true) { Avoid = FoodTraits.Fructans };
    private static readonly IntoleranceSettings SmallFine = FructanAvoider with { SmallAmountsFine = FoodTraits.Fructans };

    private static DoseContent Content(decimal per100, string unit, decimal grams) => new(
        new Dictionary<FoodTraits, decimal> { [FoodTraits.Fructans] = per100 },
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { [unit] = grams });

    private static FlaggedIngredient FlourFlag(DoseClass dose) =>
        new("Mehl", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false, LactoseLoad.None, null,
            Contains: FoodTraits.Fructans | FoodTraits.Gluten, CanonicalName: "mehl",
            Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructans] = dose });

    [Fact]
    public void Fructans_AreDosable() => Assert.Equal(FoodTraits.Fructans, TraitDoseRule.Dosable & FoodTraits.Fructans);

    [Fact]
    public void ClassifyRecipe_FlourAndGarlic_AddUpPerDish()
    {
        // Per serving for four: 1 EL flour 0.0325 g, half a clove 0.087 g; together still below 0.15 g.
        DoseLine[] lines =
        [
            new(FoodTraits.Fructans | FoodTraits.Gluten, new Quantity(1, "EL"), Flour),
            new(FoodTraits.Fructans, new Quantity(0.5m, "Zehe"), Garlic),
        ];
        Assert.All(TraitDoseRule.ClassifyRecipe(lines, 4, Thresholds), c => Assert.Equal(DoseClass.Small, c![FoodTraits.Fructans]));

        // Three tablespoons of flour more for the same four: 0.13 g + 0.087 g reach the cut-off.
        DoseLine[] more = [lines[0] with { Amount = new Quantity(4, "EL") }, lines[1]];
        Assert.All(TraitDoseRule.ClassifyRecipe(more, 4, Thresholds), c => Assert.Equal(DoseClass.Large, c![FoodTraits.Fructans]));
    }

    [Fact]
    public void SmallFlour_IsFine_ForTheFructanSwitch_ButGlutenStillCounts()
    {
        var flag = FlourFlag(DoseClass.Small);
        var coeliac = SmallFine with { Avoid = FoodTraits.Fructans | FoodTraits.Gluten };

        Assert.True(VerdictRule.IsProblematic(flag, FructanAvoider));
        Assert.False(VerdictRule.IsProblematic(flag, SmallFine));
        Assert.True(VerdictRule.IsLiftedBySmallAmount(flag, [SmallFine]));
        Assert.True(VerdictRule.IsProblematic(flag, coeliac));
        Assert.Equal(FoodTraits.Gluten, VerdictRule.ConcernsFor(flag, [coeliac]).Traits);
    }

    [Theory]
    [InlineData(DoseClass.Large)]
    [InlineData(DoseClass.Unknown)]
    public void LargeOrUnknownFlour_AlwaysCounts(DoseClass dose) =>
        Assert.True(VerdictRule.IsProblematic(FlourFlag(dose), SmallFine));

    [Fact]
    public void FructoseSwitch_DoesNotLiftFructans()
    {
        var fructoseOnly = FructanAvoider with { SmallAmountsFine = FoodTraits.Fructose };

        Assert.True(VerdictRule.IsProblematic(FlourFlag(DoseClass.Small), fructoseOnly));
    }
}
