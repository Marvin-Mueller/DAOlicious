using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The substitute sheet judges the cooked form of the same food (docs/features/pollen-food-fit.md point 6)
/// per person: it never names a pollen kind that person takes cooked.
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
}
