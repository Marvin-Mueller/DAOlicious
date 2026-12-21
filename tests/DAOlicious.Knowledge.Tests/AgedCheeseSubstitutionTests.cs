using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Aged hard cheeses get young Gouda for histamine, but only grated over a dish or in a gratin:
/// where the cheese carries the dish, no swap is offered and the line stays Red. Cheddar and the
/// semi-hard cheeses get mild Butterkäse as well; Gouda gets its own young form everywhere.
/// </summary>
public class AgedCheeseSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static List<Substitution> HistamineFree(string ingredient, CookingContext context) =>
        [.. Kb.FindAll(ingredient, ingredient, context).Where(s => s.Fixes?.Histamine == true)];

    [Theory]
    [InlineData("parmesan", CookingContext.RawTopping)]
    [InlineData("parmesan", CookingContext.Baking)]
    [InlineData("grana padano", CookingContext.RawTopping)]
    [InlineData("pecorino", CookingContext.RawTopping)]
    [InlineData("sbrinz", CookingContext.RawTopping)]
    [InlineData("bergkäse", CookingContext.Baking)]
    [InlineData("gruyère", CookingContext.Baking)]
    [InlineData("greyerzer", CookingContext.Baking)]
    [InlineData("emmentaler", CookingContext.Baking)]
    [InlineData("appenzeller", CookingContext.Baking)]
    [InlineData("hartkäse", CookingContext.RawTopping)]
    public void AgedCheese_GetsYoungGouda_OverADishOrInTheOven(string ingredient, CookingContext context)
    {
        var swap = Assert.Single(HistamineFree(ingredient, context));
        Assert.Equal("Junger Gouda", swap.ToDisplay);
        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
    }

    [Theory]
    [InlineData("parmesan", CookingContext.Any)]
    [InlineData("gruyère", CookingContext.Any)]
    [InlineData("emmentaler", CookingContext.Sauce)]
    [InlineData("bergkäse", CookingContext.Searing)]
    public void AgedCheese_ThatCarriesTheDish_GetsNoHistamineSwap(string ingredient, CookingContext context) =>
        Assert.Empty(HistamineFree(ingredient, context));

    [Theory]
    [InlineData("cheddar")]
    [InlineData("cheddar käse")]
    [InlineData("fontina")]
    [InlineData("halbhartkäse")]
    [InlineData("raclettekäse")]
    [InlineData("raclette")]
    [InlineData("edamer")]
    [InlineData("tilsiter")]
    public void SemiHardCheese_GetsYoungGoudaAndButterkaese_ButNotWhereItDefinesTheDish(string ingredient)
    {
        foreach (var context in new[] { CookingContext.RawTopping, CookingContext.Baking })
        {
            var swaps = HistamineFree(ingredient, context);
            Assert.Equal(["Junger Gouda", "Butterkäse"], swaps.Select(s => s.ToDisplay));
            Assert.All(swaps, s => Assert.True(s.NotWhenDefining));
        }

        Assert.Empty(HistamineFree(ingredient, CookingContext.Any));
        Assert.Empty(HistamineFree(ingredient, CookingContext.Sauce));
    }

    [Theory]
    [InlineData("gouda", SubstitutionQuality.Acceptable)]
    [InlineData("mittelalter gouda", SubstitutionQuality.Acceptable)]
    [InlineData("alter gouda", SubstitutionQuality.Noticeable)]
    [InlineData("gereifter gouda", SubstitutionQuality.Noticeable)]
    public void Gouda_GetsItsYoungForm_AlsoWhereItCarriesTheDish(string ingredient, SubstitutionQuality quality)
    {
        foreach (var context in Enum.GetValues<CookingContext>())
        {
            var swap = Assert.Single(HistamineFree(ingredient, context));
            Assert.Equal("Junger Gouda", swap.ToDisplay);
            Assert.Equal(quality, swap.Quality);
            Assert.False(swap.NotWhenDefining);
        }
    }

    [Theory]
    [InlineData("junger gouda")]
    [InlineData("gouda jung")]
    [InlineData("gouda (jung)")]
    [InlineData("gouda, jung")]
    [InlineData("junger gouda gerieben")]
    public void YoungGouda_IsNoSwapForItself_AndKeepsItsRennetLabelCheck(string ingredient)
    {
        foreach (var context in new[] { CookingContext.Baking, CookingContext.Any })
        {
            var swaps = Kb.FindAll(ingredient, ingredient, context);

            Assert.DoesNotContain(swaps, s => s.Fixes?.Histamine == true);
            Assert.Contains(swaps, s => s.LabelCheck);
        }
    }

    [Fact]
    public void PlainFoodInAnotherForm_StaysASwap_ForItsSmokedForm() =>
        Assert.Contains(Kb.FindAll("geräucherte forelle", "geräucherte Forelle", CookingContext.Baking), s => s.ToDisplay == "Forelle (tiefgekühlt)");

    [Theory]
    [InlineData("veganer gouda")]
    [InlineData("veganer cheddar")]
    [InlineData("gouda (vegan)")]
    public void VeganCheese_GetsNoDairyCheeseAsSwap(string ingredient) =>
        Assert.Empty(HistamineFree(ingredient, CookingContext.Baking));

    [Fact]
    public void VegetarianGouda_KeepsTheYoungFormAsSwap() =>
        Assert.Contains(HistamineFree("vegetarischer gouda", CookingContext.Baking), s => s.ToDisplay == "Junger Gouda");

    [Fact]
    public void Butterkaese_IsWellTolerated_AndKeepsLowLactose()
    {
        var own = Kb.LookupProfile("butterkäse", "Butterkäse");

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(LactoseLoad.Low, own.Lactose.Load);
    }

    [Fact]
    public void YoungGouda_IsWellTolerated_AndKeepsLowLactose()
    {
        var own = Kb.LookupProfile("junger gouda", "Junger Gouda");

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(LactoseLoad.Low, own.Lactose.Load);
    }
}
