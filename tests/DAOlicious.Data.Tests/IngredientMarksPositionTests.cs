using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

public class IngredientMarksPositionTests
{
    private static FlaggedIngredientDto Flag(string name, string role) =>
        new(name, role, "Avoid", [], false, "None", null, CanonicalName: name);

    [Fact]
    public void PositionOf_TakesTheVeryFlagFirst_ThenTheOneForTheSameFood()
    {
        FlaggedIngredientDto[] reasons = [Flag("salz", "garnish"), Flag("senf", "garnish"), Flag("senf", "supporting")];

        Assert.Equal(2, IngredientMarks.PositionOf(reasons, reasons[2]));
        Assert.Equal(1, IngredientMarks.PositionOf(reasons, Flag("Senf", "defining")));
        Assert.Equal(-1, IngredientMarks.PositionOf(reasons, Flag("pfeffer", "garnish")));
    }
}
