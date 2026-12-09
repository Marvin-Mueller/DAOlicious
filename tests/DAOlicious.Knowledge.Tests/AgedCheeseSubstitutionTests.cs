using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Aged hard cheeses get young Gouda for histamine, but only grated over a dish or in a gratin:
/// where the cheese carries the dish, no swap is offered and the line stays Red.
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

    [Fact]
    public void YoungGouda_IsWellTolerated_AndKeepsLowLactose()
    {
        var own = Kb.LookupProfile("junger gouda", "Junger Gouda");

        Assert.NotNull(own);
        Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        Assert.Equal(LactoseLoad.Low, own.Lactose.Load);
    }
}
