using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Shopping cost of a recipe or week from the household's paid prices (docs/features/budget.md).</summary>
public sealed class ShoppingCostTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private static ShoppingEntry Entry(string name, bool basic = false) =>
        new("", name, null, null, null, [], false, "r", "Rezept", false, Basic: basic);

    private static Dictionary<string, PaidPrice> Prices(params (string Name, decimal Amount)[] prices) =>
        prices.ToDictionary(p => ShoppingPriceStore.Key(p.Name), p => new PaidPrice(ShoppingPriceStore.Key(p.Name), p.Name, p.Amount, null, At));

    [Fact]
    public void AllPriced_SumsEachItemOnce()
    {
        var cost = ShoppingCost.Of(
            [Entry("Kartoffeln"), Entry("Hafersahne"), Entry("kartoffeln ")],
            Prices(("Kartoffeln", 3.20m), ("Hafersahne", 2.10m)));

        Assert.Equal(new ShoppingCost(5.30m, 2, 0, 0, 5.30m), cost);
        Assert.True(cost.Estimable);
    }

    [Fact]
    public void Basics_AreLeftOut_AndCounted()
    {
        var cost = ShoppingCost.Of(
            [Entry("Kartoffeln"), Entry("Salz", basic: true), Entry("Olivenöl", basic: true)],
            Prices(("Kartoffeln", 3.20m), ("Olivenöl", 9.90m)));

        Assert.Equal(new ShoppingCost(3.20m, 1, 0, 2, 3.20m), cost);
    }

    [Fact]
    public void LineTheRecipeLeavesOut_CostsNothing()
    {
        var cost = ShoppingCost.Of(
            [Entry("Kartoffeln"), Entry("Knoblauch") with { LeftOut = true }], Prices(("Kartoffeln", 3.20m), ("Knoblauch", 1.10m)));

        Assert.Equal(new ShoppingCost(3.20m, 1, 0, 0, 3.20m), cost);
    }

    [Fact]
    public void ItemBoughtForOneRecipe_IsNoBasic_EvenIfAnotherHasItAtHome()
    {
        var cost = ShoppingCost.Of([Entry("Zucker", basic: true), Entry("Zucker")], Prices(("Zucker", 1.50m)));

        Assert.Equal(new ShoppingCost(1.50m, 1, 0, 0, 1.50m), cost);
    }

    [Fact]
    public void Unpriced_AreCounted_NeverEstimated()
    {
        var cost = ShoppingCost.Of([Entry("Kartoffeln"), Entry("Lauch")], Prices(("Kartoffeln", 3.20m)));

        Assert.Equal(new ShoppingCost(3.20m, 1, 1, 0, 3.20m), cost);
        Assert.True(cost.Estimable); // half is enough
    }

    [Fact]
    public void LessThanHalfPriced_IsNotEstimable()
    {
        var cost = ShoppingCost.Of([Entry("Kartoffeln"), Entry("Lauch"), Entry("Rüebli")], Prices(("Kartoffeln", 3.20m)));

        Assert.False(cost.Estimable);
        Assert.False(cost.NoPrices);
    }

    [Fact]
    public void NoPrices_ShowsNothing()
    {
        var cost = ShoppingCost.Of([Entry("Kartoffeln")], Prices());

        Assert.True(cost.NoPrices);
        Assert.False(cost.Estimable);
    }

    [Fact]
    public void ForRecipe_PricesTheSubstitute_AndSkipsBasics()
    {
        var recipe = new RecipeDetail(
            "gratin", "Kartoffelgratin", "manual", Verdict.Yellow, HasUnfixableCore: false,
            Ingredients:
            [
                new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining", Item: "Kartoffeln"),
                new("200 ml Sahne", "sahne", 200, "ml", "Supporting", Item: "Sahne"),
                new("1 Prise Salz", "salz", null, null, "Garnish", Item: "Salz", Basic: true),
            ],
            Flags:
            [
                new("Sahne", "supporting", "WellTolerated", [], false, "High",
                    new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne"),
            ],
            Instructions: []);
        var party = new List<ShoppingPerson> { new("Robin", new IntoleranceSettings(false, true, true)) };

        var cost = ShoppingCost.ForRecipe(recipe, party, null, null,
            Prices(("Kartoffeln", 3.20m), ("Sahne", 1.00m), ("Laktosefreie Sahne", 2.40m)));

        Assert.Equal(new ShoppingCost(5.60m, 2, 0, 1, 5.60m), cost);
        Assert.Null(cost.PerServing); // no pack sizes known
    }
}
