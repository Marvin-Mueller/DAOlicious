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

    [Theory]
    [InlineData("Kein Salz zugeben, Butter statt Öl nehmen.", "Butter")]
    [InlineData("Salz noch nicht zugeben, Öl erhitzen.", "Öl")]
    [InlineData("Ohne Butter braten.", null)]
    [InlineData("Melt without butter.", null)]
    [InlineData("Fry in oil instead of butter.", null)]
    [InlineData("Freír sin butter.", null)]
    [InlineData("Usar aceite en vez de butter.", null)]
    public void NegatedFood_GetsNoAmount(string step, string? only)
    {
        var amounts = StepAmounts.ForAll([step], [Line("1 TL Salz", "Salz", 1, "TL"), Line("2 EL Öl", "Öl", 2, "EL"), Butter])[0];
        Assert.Equal(only is null ? [] : [only], amounts.Select(a => a.Word));
    }

    [Theory]
    [InlineData("100 g Butter weich", "Butter", "Nudeln weich kochen.")]
    [InlineData("200 ml Milch warm", "Milch", "Nudeln warm machen.")]
    [InlineData("1 Zwiebel gehackt", "Zwiebel", "Alles fein gehackt untermischen.")]
    [InlineData("1 Zwiebel geschält und gewürfelt", "Zwiebel", "Nudeln gewürfelt zugeben.")]
    [InlineData("1 Zwiebel rot", "Zwiebel", "Nudeln rot färben.")]
    [InlineData("200 g red onion", "Zwiebel", "Fry the red pepper.")]
    [InlineData("200 g Weiche butter", "Butter", "Weiche Nudeln zugeben.")]
    public void OwnWordOfALine_IsAFood_NotWhatDescribesIt(string raw, string canonical, string step)
    {
        RecipeIngredientDto line = new(raw, canonical, 100, "g", "Supporting");
        Assert.Empty(StepIngredients.For(step, [line]));
        Assert.Empty(StepAmounts.ForAll([step], [line])[0]);
    }

    [Theory]
    [InlineData("200 g Basmatireis", "Reis", "Basmatireis kochen.", "Basmatireis")]
    [InlineData("2 Zucchini klein", "Gemüse", "Zucchini schneiden.", "Zucchini")]
    [InlineData("100 g Butter weich", "Butter", "Butter weich kneten.", "Butter")]
    [InlineData("500 g Kartoffeln festkochend", "Kartoffel", "Kartoffeln schälen.", "Kartoffeln")]
    [InlineData("3 Eier Grösse M", "Ei", "Eier verquirlen.", "Eier")]
    public void OwnWordOfALine_FindsItsStep(string raw, string canonical, string step, string word) =>
        Assert.Equal(word, Only(step, new RecipeIngredientDto(raw, canonical, 100, "g", "Supporting"))?.Word);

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

    private static readonly RecipeIngredientDto[] Dough = [Line("500 g Mehl", "Mehl", 500), Line("100 g Butter", "Butter", 100), Line("80 g Zucker", "Zucker", 80)];

    [Theory]
    [InlineData("Alle Zutaten zu einem glatten Teig verkneten.")]
    [InlineData("Die Teigzutaten verkneten.")]
    [InlineData("Die trockenen Zutaten mischen.")]
    [InlineData("Alles verkneten.")]
    [InlineData("Einen M\u00fcrbeteig zubereiten.")]
    [InlineData("Knead all the ingredients into a dough.")]
    [InlineData("Mix the dry ingredients.")]
    [InlineData("Amasar todos los ingredientes.")]
    public void FoodAnotherStepMayTakeUnnamed_GetsNoAmount(string unnamed) =>
        Assert.All(
            StepAmounts.ForAll([unnamed, "Die Arbeitsfl\u00e4che mit Mehl best\u00e4uben und den Teig ausrollen.", "Butter schmelzen.", "Mit Zucker bestreuen."], Dough),
            Assert.Empty);

    [Theory]
    [InlineData("Restliche Zutaten zugeben.", true)]
    [InlineData("Unter die trockenen Zutaten r\u00fchren.", true)]
    [InlineData("Alles verr\u00fchren.", true)]
    [InlineData("Alle Zutaten verkneten.", false)]
    public void WhatWasNamedBefore_IsNotTakenAgain_ByTheRest(string later, bool shown) =>
        Assert.Equal(shown ? ["Butter", "Mehl"] : [], StepAmounts.ForAll(["Butter und Mehl verreiben.", later], Dough)[0].Select(a => a.Word).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("Die Arbeitsfl\u00e4che mit Mehl best\u00e4uben und den Teig ausrollen.")]
    [InlineData("Den Teig auf Mehl ausrollen.")]
    [InlineData("Die Form mit Butter einfetten und den Teig hineinlegen.")]
    [InlineData("Die Form mit Butter und Mehl ausstreuen.")]
    [InlineData("Die Form mit Butter ausstreichen.")]
    [InlineData("Mit Zucker bestreuen.")]
    [InlineData("Bestreuen Sie den Teig mit Zucker.")]
    [InlineData("Dust the worktop with Mehl.")]
    [InlineData("Grease the tin with Butter.")]
    [InlineData("Sprinkle with Zucker.")]
    [InlineData("Engrasar el molde con Butter.")]
    [InlineData("Espolvorear con Zucker.")]
    public void DustingGreasingAndSprinkling_TakeOnlyAShare(string step) => Assert.Empty(StepAmounts.ForAll([step], Dough)[0]);

    [Fact]
    public void ASpoonfulForTheTin_KeepsItsAmount() =>
        Assert.NotNull(Only("Die Form mit Butter einfetten.", Line("1 EL Butter", "Butter", 1, "EL")));

    [Theory]
    [InlineData("Poulet salzen und im \u00d6l rundum anbraten.", "Salz")]
    [InlineData("Salzen und pfeffern.", "Salz")]
    [InlineData("Alles gut pfeffern.", "Pfeffer")]
    [InlineData("Die Form buttern.", "Butter")]
    [InlineData("Die Form \u00f6len.", "\u00d6l")]
    [InlineData("Die Beeren zuckern.", "Zucker")]
    [InlineData("Die Form mehlen.", "Mehl")]
    public void AVerbMadeOfAFood_IsNotTheFood(string step, string food) => Assert.Null(Only(step, Line($"1 TL {food}", food, 1, "TL")));

    [Theory]
    [InlineData("Gem\u00fcse waschen und in W\u00fcrfel schneiden.", "2 Zucchini", "Gem\u00fcse", "3 Karotten", "Karotte")]
    [InlineData("K\u00e4se zugeben.", "100 g Gouda", "K\u00e4se", "50 g Parmesan", "Parmesan")]
    public void AWiderName_GetsNoSingleLinesAmount(string step, string raw, string rated, string otherRaw, string otherRated) =>
        Assert.Empty(StepAmounts.ForAll([step], [new(raw, rated, 2, null, "Supporting"), new(otherRaw, otherRated, 3, null, "Supporting")])[0]);
}
