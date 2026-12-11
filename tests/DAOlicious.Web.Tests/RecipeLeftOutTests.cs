using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Tests;

/// <summary>A Yellow recipe whose only advice is to leave lines out has an adapted view too (Marvin, 2026-12-11).</summary>
public sealed class RecipeLeftOutTests
{
    private static readonly RecipeIngredientDto[] Lines =
    [
        new("200 g Nudeln", "nudeln", 200, "g", "defining"),
        new("2 EL Sojasauce", "sojasauce", 2, "EL", "seasoning"),
        new("100 g Pilze", "pilze", 100, "g", "supporting"),
    ];

    private static FlaggedIngredientDto Flag(string name, string role, SubstitutionDto? sub = null) =>
        new(name, role, "Avoid", [], false, "None", sub);

    private static RecipeDetail Recipe(Verdict verdict, params FlaggedIngredientDto[] flags) =>
        new("ramen", "Ramen", "", verdict, false, Lines, flags, ["Alles kochen."]);

    [Fact]
    public void LeftOutLines_CountsLinesWithoutSubstituteThatDoNotCarryTheDish()
    {
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning"), Flag("Pilze", "supporting"));

        Assert.Equal(2, RecipeIngredients.LeftOutLines(recipe));
        Assert.Null(AdaptedRecipe.For(recipe)); // no substitute: the switch comes from the left-out lines alone
    }

    [Fact]
    public void LeftOutLines_SkipsSubstitutesAndLoadBearingLines()
    {
        var swap = new SubstitutionDto("Kokosaminos", "Any", "Equivalent", "");
        var recipe = Recipe(Verdict.Yellow, Flag("Sojasauce", "seasoning", swap), Flag("Pilze", "Defining"));

        Assert.Equal(0, RecipeIngredients.LeftOutLines(recipe));
    }

    [Fact]
    public void LeftOutLines_IsZeroForRed()
    {
        var recipe = Recipe(Verdict.Red, Flag("Sojasauce", "seasoning"));

        Assert.Equal(0, RecipeIngredients.LeftOutLines(recipe));
    }
}
