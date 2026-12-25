using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which amounts the cooking mode puts into a step's sentence, and which it leaves to the list.</summary>
public sealed class StepAmountsTests
{
    private static RecipeIngredientDto Line(string raw, string item, double? amount = 1, string? unit = "g") =>
        new(raw, item, amount, unit, "Supporting", item);

    private static readonly RecipeIngredientDto Potatoes = Line("200 g Kartoffeln", "Kartoffeln", 200);
    private static readonly RecipeIngredientDto Butter = Line("20 g Butter", "Butter", 20);

    private static StepAmount? Only(string step, params RecipeIngredientDto[] lines) =>
        StepAmounts.ForAll([step], lines)[0].SingleOrDefault();

    [Theory]
    [InlineData("Kartoffeln schälen.", true)]
    [InlineData("Wasser aufkochen. Kartoffeln zugeben.", true)]
    [InlineData("Die Kartoffeln schälen.", false)]
    [InlineData("Mit den gewaschenen Kartoffeln belegen.", false)]
    public void Amount_GoesInFront_OnlyWhereTheGrammarAllowsIt(string step, bool before) =>
        Assert.Equal(new StepAmount(0, "Kartoffeln", before), Only(step, Potatoes));

    [Theory]
    [InlineData("Die Form mit der Hälfte der Butter einfetten.")]
    [InlineData("Etwas Butter erhitzen.")]
    [InlineData("Restliche Butter zugeben.")]
    [InlineData("10 g Butter schmelzen.")]
    [InlineData("Einen Löffel Butter schmelzen.")]
    [InlineData("Butter schmelzen, dann mehr Butter zugeben.")]
    [InlineData("Butterflocken darauf verteilen.")]
    [InlineData("Melt some butter.")]
    [InlineData("Derretir la mitad de la butter.")]
    public void Amount_IsLeftToTheList_WhenItMayBeOnlyAShare(string step) => Assert.Null(Only(step, Butter));

    [Fact]
    public void FoodNamedInTwoSteps_MayBeShared_UnlessItWasOnlyCutFirst()
    {
        var shared = StepAmounts.ForAll(["Butter schmelzen.", "Butter unterrühren."], [Butter]);
        Assert.All(shared, Assert.Empty);

        var mixed = StepAmounts.ForAll(["Butter verrühren.", "Butter auf den Teig geben."], [Butter]);
        Assert.All(mixed, Assert.Empty);

        var cut = StepAmounts.ForAll(["Kartoffeln schälen und schneiden.", "Kartoffelscheiben kochen."], [Potatoes]);
        _ = Assert.Single(cut[0]);
        Assert.Empty(cut[1]);

        var half = StepAmounts.ForAll(["Kartoffeln schälen.", "Die Hälfte der Kartoffeln kochen."], [Potatoes]);
        Assert.All(half, Assert.Empty);
    }

    [Fact]
    public void FoodOnTwoLines_AndLinesThatSayMore_StayInTheList()
    {
        Assert.Null(Only("Butter schmelzen.", Butter, Line("1 EL Butter für die Form", "Butter für die Form", 1, "EL")));
        Assert.Null(Only("Butter schmelzen.", Line("50 g Butter oder Margarine", "Butter", 50)));
        Assert.Null(Only("Butter schmelzen.", Line("50 g Butter, davon 10 g für die Form", "Butter", 50)));
        Assert.Null(Only("Salz zugeben.", Line("Salz", "Salz", null, null)));
    }

    [Fact]
    public void SplitAt_FindsTheWholeWordOnly()
    {
        var amount = new StepAmount(0, "Ei", true);
        Assert.Null(amount.SplitAt("Eis und Reis"));
        Assert.Equal(("Eis mit ", "."), amount.SplitAt("Eis mit Ei."));
    }
}
