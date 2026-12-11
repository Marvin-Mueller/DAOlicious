using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The substitute sheet judges the cooked form of the same food (docs/features/pollen-food-fit.md point 6)
/// per person, and any other substitute cooked where its line is: it never names a pollen kind that person takes cooked.
/// </summary>
public sealed class SubstituteFitCookedTests
{
    private static readonly SubstitutionDto Stewed = new(
        "Gedünsteter Apfel", "Any", "Noticeable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Fructose", "BirchPollenFoods"], []), Cooks: true);

    private static readonly FlaggedIngredientDto RawApple =
        new("Apfel", "defining", "WellTolerated", [], false, "None", Stewed,
            Contains: ["Fructose", "BirchPollenFoods"], Alternatives: [Stewed], CanonicalName: "apfel",
            Heat: "raw", HeatLabile: ["BirchPollenFoods"]);

    [Fact]
    public void Concerns_LeaveOutTheKindTakenCooked()
    {
        var person = new IntoleranceSettings(false, false, true)
        {
            Avoid = FoodTraits.BirchPollenFoods | FoodTraits.Fructose,
            CookedFine = FoodTraits.BirchPollenFoods,
        };

        var fit = SubstituteFit.For(RawApple, Stewed, [person]);

        Assert.Equal([0], fit.NotFor);
        Assert.Equal(FoodTraits.Fructose, fit.Concerns!.Traits);
    }

    /// <summary>Apple sauce for egg in a baked cake takes the heat state of its line (cooked_away, ADR 0071).</summary>
    private static readonly SubstitutionDto AppleSauce = new(
        "Apfelmus (ungesüsst)", "Baking", "Noticeable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Fructose", "Sorbitol", "BirchPollenFoods"], []),
        CookedAway: ["BirchPollenFoods"]);

    private static readonly FlaggedIngredientDto Egg =
        new("Ei", "supporting", "WellTolerated", [], false, "None", AppleSauce,
            Contains: ["Egg"], Alternatives: [AppleSauce], CanonicalName: "ei");

    private static readonly IntoleranceSettings EggAndBirch =
        new(false, false, true) { Avoid = FoodTraits.Egg | FoodTraits.BirchPollenFoods };

    [Fact]
    public void SwapOnAHeatedLine_FitsSomeoneWhoTakesItsKindCooked() =>
        Assert.True(SubstituteFit.For(Egg, AppleSauce, [EggAndBirch with { CookedFine = FoodTraits.BirchPollenFoods }]).FitsAll);

    [Fact]
    public void SwapOnAHeatedLine_NamesTheKindOnlyForWhoDoesNotTakeItCooked()
    {
        var cooked = EggAndBirch with { Avoid = EggAndBirch.Avoid | FoodTraits.Sorbitol, CookedFine = FoodTraits.BirchPollenFoods };

        var alone = SubstituteFit.For(Egg, AppleSauce, [cooked]);
        var both = SubstituteFit.For(Egg, AppleSauce, [cooked, EggAndBirch]);

        Assert.Equal(FoodTraits.Sorbitol, alone.Concerns!.Traits);
        Assert.Equal([0, 1], both.NotFor);
        Assert.Equal(FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods, both.Concerns!.Traits);
    }

    [Fact]
    public void ToDomain_ReadsCookedAway_PollenKindsOnly()
    {
        var stored = AppleSauce with { CookedAway = ["BirchPollenFoods", "Milk", "Unknown"] };

        Assert.Equal(FoodTraits.BirchPollenFoods, RecipeEvaluation.ToDomain(stored).CookedAway);
        Assert.Equal(FoodTraits.None, RecipeEvaluation.ToDomain(AppleSauce with { CookedAway = null }).CookedAway);
    }
}
