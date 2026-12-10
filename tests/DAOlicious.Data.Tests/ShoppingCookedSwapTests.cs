using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// The cooked form of the same food (docs/features/pollen-food-fit.md point 6) is bought as the food itself:
/// the shopping list keeps the apples, the cooking is part of the recipe.
/// </summary>
public sealed class ShoppingCookedSwapTests
{
    private static readonly IntoleranceSettings Birch = new(false, false, true) { Avoid = FoodTraits.BirchPollenFoods };
    private static readonly ShoppingPerson Cooked = new("Robin", Birch with { CookedFine = FoodTraits.BirchPollenFoods });
    private static readonly ShoppingPerson Strict = new("Kim", Birch);

    private static int _next;
    private static string NewId() => $"c{Interlocked.Increment(ref _next)}";

    private static readonly SubstitutionDto Stewed = new(
        "Gedünsteter Apfel", "Any", "Noticeable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["BirchPollenFoods"], []), Cooks: true);

    private static RecipeDetail Muesli() => new(
        "muesli",
        "Birchermüesli",
        "manual",
        Verdict.Yellow,
        HasUnfixableCore: false,
        Ingredients: [new("2 Äpfel", "apfel", 2, null, "Defining")],
        Flags:
        [
            new("Apfel", "defining", "WellTolerated", [], false, "None", Stewed,
                Contains: ["BirchPollenFoods"], Alternatives: [Stewed], CanonicalName: "apfel",
                Heat: "raw", HeatLabile: ["BirchPollenFoods"]),
        ],
        Instructions: []);

    [Fact]
    public void CookedSwap_KeepsTheFoodOnTheList()
    {
        var apple = Assert.Single(ShoppingList.FromRecipe(Muesli(), [Cooked], NewId));

        Assert.Equal("Äpfel", apple.Name);
        Assert.Null(apple.Replaces);
        Assert.False(apple.NoSubstituteKnown);
    }

    [Fact]
    public void CookedSwap_ForSomeOfTheTable_MarksTheFoodForTheOthers()
    {
        var apple = Assert.Single(ShoppingList.FromRecipe(Muesli(), [Cooked, Strict], NewId));

        Assert.Null(apple.Replaces);
        Assert.Equal(["Kim"], apple.ForPeople);
        Assert.True(apple.NoSubstituteKnown);
    }

    [Fact]
    public void CookedSwap_KeepsAnUnmatchedFlagOnTheList()
    {
        var recipe = Muesli() with { Ingredients = [new("1 Prise Salz", "salz", 1, null, "Seasoning")] };

        var entries = ShoppingList.FromRecipe(recipe, [Cooked], NewId);

        var apple = Assert.Single(entries, e => e.Name == "Apfel");
        Assert.Null(apple.Replaces);
        Assert.Equal(["Robin"], apple.ForPeople);
    }
}
