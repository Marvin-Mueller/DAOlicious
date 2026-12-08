using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Cost per serving from the pack sizes of paid prices (wish 27c, docs/features/budget.md point 4).</summary>
public sealed class ShoppingCostPackTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private static ShoppingEntry Entry(string name, double? amount, string? unit) =>
        new("", name, amount, unit, null, [], false, "r", "Rezept", false);

    private static Dictionary<string, PaidPrice> Prices(params (string Name, decimal Amount, PackSize? Pack)[] prices) =>
        prices.ToDictionary(p => ShoppingPriceStore.Key(p.Name), p => new PaidPrice(ShoppingPriceStore.Key(p.Name), p.Name, p.Amount, null, At, p.Pack));

    private static readonly PackSize Litre = new(1000m, PackSize.Millilitres);
    private static readonly PackSize Kilo = new(1000m, PackSize.Grams);

    [Fact]
    public void KnownPack_UsesItsShare_AndBuysWholePacks()
    {
        var cost = ShoppingCost.Of(
            [Entry("Hafermilch", 2, "dl"), Entry("Kartoffeln", 1.5, "kg")],
            Prices(("Hafermilch", 2.00m, Litre), ("Kartoffeln", 3.00m, Kilo)));

        Assert.Equal(2.00m + (2 * 3.00m), cost.Sum); // one carton, two bags
        Assert.Equal(0.40m + 4.50m, cost.Used);
        Assert.Equal(2, cost.Shared);
    }

    [Fact]
    public void UnknownPackOrUnitsThatDoNotConvert_CountTheWholePack()
    {
        var cost = ShoppingCost.Of(
            [Entry("Reis", 200, "g"), Entry("Sahne", 2, "el"), Entry("Lauch", null, null), Entry("Butter", 50, "g")],
            Prices(("Reis", 2.40m, null), ("Sahne", 1.80m, new PackSize(250m, PackSize.Millilitres)), ("Lauch", 1.20m, new PackSize(1m, PackSize.Pieces)),
                ("Butter", 3.00m, new PackSize(250m, PackSize.Millilitres))));

        Assert.Equal(8.40m, cost.Sum);
        Assert.Equal(8.40m, cost.Used);
        Assert.Equal(0, cost.Shared);
    }

    [Fact]
    public void SameItemInSeveralLines_IsAddedUp()
    {
        var cost = ShoppingCost.Of(
            [Entry("Eier", 2, null), Entry("Eier", 3, "Stück")],
            Prices(("Eier", 4.80m, new PackSize(6m, PackSize.Pieces))));

        Assert.Equal(4.80m, cost.Sum);
        Assert.Equal(4.00m, cost.Used);
    }

    [Fact]
    public void PerServing_NeedsPortions_AndEveryPriceWithAPack()
    {
        var entries = new[] { Entry("Hafermilch", 5, "dl"), Entry("Reis", 300, "g") };

        var shared = ShoppingCost.Of(entries, Prices(("Hafermilch", 2.00m, Litre), ("Reis", 2.40m, Kilo))) with { Portions = 4 };
        var none = ShoppingCost.Of(entries, Prices(("Hafermilch", 2.00m, null), ("Reis", 2.40m, null))) with { Portions = 4 };
        var week = ShoppingCost.Of(entries, Prices(("Hafermilch", 2.00m, Litre), ("Reis", 2.40m, Kilo)));

        Assert.Equal(0.43m, shared.PerServing); // (1.00 + 0.72) / 4
        Assert.Null(none.PerServing);
        Assert.Null(week.PerServing);
    }

    [Fact]
    public void PerServing_IsHidden_WhenOnePriceHasNoPack()
    {
        // One unshared 6.00 item would otherwise read as 1.50 per serving on its own.
        var entries = new[] { Entry("Hafermilch", 5, "dl"), Entry("Käse", 200, "g") };

        var mixed = ShoppingCost.Of(entries, Prices(("Hafermilch", 2.00m, Litre), ("Käse", 6.00m, null))) with { Portions = 4 };

        Assert.Equal(1, mixed.Shared);
        Assert.Equal(2, mixed.Priced);
        Assert.Equal(8.00m, mixed.Sum);
        Assert.Null(mixed.PerServing);
    }

    [Fact]
    public void ForRecipe_DividesByTheHeadcount()
    {
        var recipe = new RecipeDetail(
            "risotto", "Risotto", "manual", Verdict.Green, HasUnfixableCore: false,
            Ingredients: [new("300 g Reis", "reis", 300, "g", "Defining", Item: "Reis")],
            Flags: [], Instructions: [], Servings: 2);
        var party = new List<ShoppingPerson> { new("Robin", new IntoleranceSettings(false, false, false)) };

        var cost = ShoppingCost.ForRecipe(recipe, party, 4, null, Prices(("Reis", 2.00m, Kilo)));

        Assert.Equal(4, cost.Portions);
        Assert.Equal(2.00m, cost.Sum); // 600 g from one 1 kg bag
        Assert.Equal(0.30m, cost.PerServing); // 1.20 / 4
    }
}
