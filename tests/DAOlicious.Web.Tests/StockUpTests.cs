using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Tests;

/// <summary>What is worth buying ahead abroad, and how much of it.</summary>
public sealed class StockUpTests
{
    private static readonly Market German = new("de", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("ch", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly DateTimeOffset At = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly PackSize Kilo = new(1000, PackSize.Grams), Pound = new(500, PackSize.Grams);

    [Fact]
    public void AWeeklyItem_ThatKeepsAndIsCheaper_IsSuggestedForUpToSixPacks()
    {
        var found = Assert.Single(For("Reis", 2m, 4m, Kilo));

        Assert.Equal((6, new PackSize(6000, PackSize.Grams), 6, false, German), (found.Packs, found.Size, found.Weeks, found.Freeze, found.Market));
        var line = found.ToEntry("1", "Ada");
        Assert.Equal((6, "kg", "de", 6), (line.Amount, line.Unit, line.MarketId, StockBatch.Packs(line)));
    }

    [Fact]
    public void Meat_StaysWithinTheAllowanceOfThoseWhoComeAlong_AndGoesIntoTheFreezer()
    {
        Assert.Equal((2, true), Shape(Assert.Single(For("Hackfleisch", 5m, 10m, Pound))));
        Assert.Equal((4, true), Shape(Assert.Single(For("Hackfleisch", 5m, 10m, Pound, people: 2))));
        Assert.Empty(For("Hackfleisch", 5m, 10m, Kilo));
    }

    [Theory]
    [InlineData("Milch")] // does not keep long enough
    [InlineData("Lachsfilet")]
    [InlineData("Reis 1 kg")] // somebody chose the amount
    public void WhatDoesNotKeep_OrHasItsAmount_IsLeftAlone(string name) => Assert.Empty(For(name, 2m, 4m, Kilo));

    [Fact]
    public void NothingIsSuggested_WithoutAPack_ACheaperPrice_OrAShopAbroad()
    {
        Assert.Empty(For("Reis", 2m, 4m, null));
        Assert.Empty(For("Reis", 4m, 2m, Kilo));
        Assert.Empty(For("Reis", 2m, 4m, Kilo, trip: [Swiss]));
        Assert.Empty(For("Reis", 2m, null, Kilo));
    }

    [Fact]
    public void WhatIsAtHome_IsNotBoughtAgain()
    {
        Assert.Equal(6, Assert.Single(For("Reis", 2m, 4m, Kilo, pantry: [Row()])).Packs); // 8 weeks fit, one is there
        Assert.Equal(3, Assert.Single(For("Reis", 2m, 4m, Kilo, pantry: [Row(new PantryAmount(5, "kg"))])).Packs);
        Assert.Empty(For("Reis", 2m, 4m, Kilo, pantry: [Row(new PantryAmount(8, "kg"))]));
    }

    [Fact]
    public void AnOpenLine_IsSuggestedUnlessItHasAnAmountOrAnotherShop()
    {
        _ = Assert.Single(For("Reis", 2m, 4m, Kilo, open: [Line("")]));
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("500 g")]));
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("") with { MarketId = Swiss.Id }]));
    }

    [Theory]
    [InlineData("Basmatireis", "rice-pasta")]
    [InlineData("Weissmehl", "flour-oats")]
    [InlineData("Rindshackfleisch", "mince")]
    [InlineData("Pouletbrust", "poultry")]
    [InlineData("Milchreis gekocht", null)]
    [InlineData("Veganes Hackfleisch", null)]
    [InlineData("Lachssteak", null)]
    [InlineData("Thunfischfilet", null)]
    [InlineData("Rohschinken", null)]
    [InlineData("Pouletwurst", null)]
    [InlineData("Zuckermais", null)]
    public void OnlyFoodsThatKeep_AreKnown(string name, string? key) => Assert.Equal(key, StockFoods.Default.Of(name)?.Key);

    private static (int, bool) Shape(StockSuggestion s) => (s.Packs, s.Freeze);

    private static PantryItem Row(params PantryAmount[] amounts) => new(ShoppingList.KeyOf("Reis"), "Reis", amounts, "pantry", Today);

    private static PaidPrice Paid(string name, decimal amount, Market market, PackSize? pack) =>
        new("X", name, amount, market.Name, At, pack, Currency.Franc) { Paid = new Money(amount, MarketCountry.Currency(market)!) };

    private static ShoppingLine Line(string quantity) =>
        new(ShoppingList.KeyOf("Reis"), "Reis", quantity, [], [], false, [], false, Department: "pantry");

    private static IReadOnlyList<StockSuggestion> For(
        string name, decimal there, decimal? here, PackSize? pack, int people = 1, IReadOnlyList<Market>? trip = null,
        IReadOnlyList<PantryItem>? pantry = null, IReadOnlyList<ShoppingLine>? open = null)
    {
        int[] weeks = [-28, -21, -14, -7];
        var habits = weeks.Aggregate<int, IReadOnlyList<BuyingHabit>>(
            [], (all, d) => BuyingHabits.Buy(all, ShoppingList.KeyOf(name), name, "pantry", own: true, Today.AddDays(d)));
        PaidPrice[] paid = here is { } home ? [Paid(name, there, German, pack), Paid(name, home, Swiss, pack)] : [Paid(name, there, German, pack)];
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(name)] = paid };
        var final = new FinalPrices(MarketCountry.Switzerland, [German, Swiss], null, new BorderParty([], people, people), Today);
        return StockUp.For(habits, open ?? [], pantry ?? [], trip ?? [German], prices, final, StockFoods.Default, Today);
    }
}
