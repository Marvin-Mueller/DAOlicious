using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Flags stored before the single pulses existed (scanned products are not re-rated): "legumes"
/// alone must never read as fine for someone who avoids one pulse.
/// </summary>
public class LegumeKindsReadTests
{
    private static FlaggedIngredientDto Stored(params string[] contains) =>
        new("Erbsenprotein", "Defining", "WellTolerated", [], false, "None", null, Contains: contains);

    [Fact]
    public void OldFlag_WithLegumesOnly_MayBeAnyKind()
    {
        var flag = RecipeEvaluation.ToDomain(Stored("Legumes"));

        Assert.Equal(FoodTraits.Legumes, flag.Contains);
        Assert.Equal(LegumeKinds.All, flag.MayContain);
    }

    [Fact]
    public void NewFlag_KeepsItsKind()
    {
        var flag = RecipeEvaluation.ToDomain(Stored("Legumes", "Lentil"));

        Assert.Equal(FoodTraits.Legumes | FoodTraits.Lentil, flag.Contains);
        Assert.Equal(FoodTraits.None, flag.MayContain);
    }
}
