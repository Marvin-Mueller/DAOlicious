using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Stored heat states (flags_version 8, ADR 0071) are read leniently: only "heated" lifts anything.</summary>
public sealed class HeatFlagsReadTests
{
    private static FlaggedIngredientDto Apple(string? heat, IReadOnlyList<string>? labile) =>
        new("Apfel", "Defining", "WellTolerated", [], false, "None", null,
            Contains: ["BirchPollenFoods"], CanonicalName: "apfel", Heat: heat, HeatLabile: labile);

    [Fact]
    public void ToDomain_ReadsHeatAndLabileKinds()
    {
        var flag = RecipeEvaluation.ToDomain(Apple("heated", ["BirchPollenFoods"]));

        Assert.Equal(HeatState.Heated, flag.Heat);
        Assert.Equal(FoodTraits.BirchPollenFoods, flag.CookedAway);
    }

    [Theory]
    [InlineData("raw")]
    [InlineData("unknown")]
    [InlineData("2")]
    [InlineData("baked")]
    [InlineData(null)]
    public void ToDomain_AnythingButHeated_LiftsNothing(string? heat) =>
        Assert.Equal(FoodTraits.None, RecipeEvaluation.ToDomain(Apple(heat, ["BirchPollenFoods"])).CookedAway);

    [Fact]
    public void ToDomain_NonPollenLabileKinds_AreDropped() =>
        Assert.Equal(FoodTraits.None, RecipeEvaluation.ToDomain(Apple("heated", ["Milk"])).CookedAway);
}
