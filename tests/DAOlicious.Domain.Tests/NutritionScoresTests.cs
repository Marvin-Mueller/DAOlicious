using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Nutri-Score 2023 method and the balanced-plate check (wish 12e, ADR 0031).</summary>
public sealed class NutritionScoresTests
{
    private static Nutrients Per100g(decimal kcal, decimal sugars, decimal saturates, decimal salt, decimal protein, decimal fibre) =>
        new(kcal, 0, saturates, 0, sugars, fibre, protein, salt);

    [Theory]
    [InlineData(-15, 'A')]
    [InlineData(0, 'A')]
    [InlineData(1, 'B')]
    [InlineData(2, 'B')]
    [InlineData(3, 'C')]
    [InlineData(10, 'C')]
    [InlineData(11, 'D')]
    [InlineData(18, 'D')]
    [InlineData(19, 'E')]
    public void Letter_FollowsTheGeneralFoodBoundaries(int score, char letter) =>
        Assert.Equal(letter, NutriScore2023.Letter(score));

    [Fact]
    public void LightVegetableDish_IsA()
    {
        // N: energy 418 kJ = 1, sugars 0, saturates 0, salt 0.3 = 1 -> 2.
        // P: protein 5 = 2, fibre 3.5 = 1, vegetables 50 % = 1 -> 4.
        var values = Per100g(kcal: 100, sugars: 2, saturates: 0.5m, salt: 0.3m, protein: 5, fibre: 3.5m);
        Assert.Equal(-2, NutriScore2023.Score(values, 50));
        Assert.Equal('A', NutriScore2023.Grade(values, 50));
    }

    [Fact]
    public void FromElevenNegativePoints_ProteinDoesNotCount_ExceptForCheese()
    {
        // N: energy 1255 kJ = 3, sugars 15 = 4, saturates 8 = 7, salt 1.1 = 5 -> 19; protein 10 = 4.
        var values = Per100g(kcal: 300, sugars: 15, saturates: 8, salt: 1.1m, protein: 10, fibre: 0);
        Assert.Equal(19, NutriScore2023.Score(values, 0));
        Assert.Equal('E', NutriScore2023.Grade(values, 0));
        Assert.Equal(15, NutriScore2023.Score(values, 0, cheese: true));
        Assert.Equal('D', NutriScore2023.Grade(values, 0, cheese: true));
    }

    [Fact]
    public void RedMeat_CapsProteinAtTwoPoints()
    {
        var values = Per100g(kcal: 150, sugars: 0, saturates: 2, salt: 0.5m, protein: 20, fibre: 0);
        // N: 628 kJ = 1, saturates 2 = 1, salt 0.5 = 2 -> 4; protein 20 = 7, capped to 2.
        Assert.Equal(-3, NutriScore2023.Score(values, 0));
        Assert.Equal(2, NutriScore2023.Score(values, 0, redMeat: true));
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(41, 1)]
    [InlineData(61, 2)]
    [InlineData(80, 2)]
    [InlineData(81, 5)]
    public void FruitVegLegumePoints_Steps(int percent, int points) =>
        Assert.Equal(points, NutriScore2023.FruitVegLegumePoints(percent));

    [Fact]
    public void Plate_WithAllThreeParts()
    {
        var parts = PlateCheck.Parts(
            [new(FoodGroup.Vegetable, 300), new(FoodGroup.Protein, 150), new(FoodGroup.Starch, 200), new(FoodGroup.Fat, 20)]);
        Assert.Equal(PlateParts.All, parts);
        Assert.Equal(3, PlateCheck.Count(parts));
    }

    [Fact]
    public void Plate_AGarnishIsNoPart()
    {
        // 30 g parsley on 600 g pasta and cream: under a tenth of the weight.
        var parts = PlateCheck.Parts([new(FoodGroup.Starch, 400), new(FoodGroup.Fat, 200), new(FoodGroup.Vegetable, 30)]);
        Assert.Equal(PlateParts.Starch, parts);
        Assert.Equal(1, PlateCheck.Count(parts));
    }

    [Fact]
    public void Plate_LegumesAndCheeseCountAsProtein_NothingCountedIsNone()
    {
        Assert.Equal(PlateParts.Protein, PlateCheck.Parts([new(FoodGroup.Legume, 100), new(FoodGroup.Cheese, 50)]));
        Assert.Equal(PlateParts.None, PlateCheck.Parts([]));
    }
}
