using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Tests;

/// <summary>What a price means in the end: per kilogram, with the export slip and the home VAT.</summary>
public sealed class FinalPricesTests
{
    private static readonly Market German = new("de", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("ch", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly DateTimeOffset At = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly BorderParty Alone = new([], 1, 1);

    [Theory]
    [InlineData(40, 1000, 13)] // the receipt is still too low: as paid
    [InlineData(60, 935, 19)] // without the 7 % that come back
    [InlineData(300, 959, 17)] // above the value limit: 2.6 % on the net value on top
    public void TheReceiptDecides_WhatAPriceAbroadMeans(int euros, int cents, int percent)
    {
        var gap = On(euros).Compare(Paid(10m, German), Paid(11.50m, Swiss));

        Assert.NotNull(gap);
        Assert.Equal((cents / 100m, percent, euros > 50), (decimal.Round(gap.There, 2), gap.Percent, gap.Refund));
        Assert.Equal(11.50m, gap.Here);
    }

    [Fact]
    public void DifferentPacks_CompareByTheKilogram()
    {
        var gap = On(0).Compare(Paid(8m, Swiss, new PackSize(1000, PackSize.Grams)), Paid(5m, German, new PackSize(500, PackSize.Grams)));

        Assert.Equal(new PriceGap(8m, 10m, PackSize.Grams, false), gap);
        Assert.Null(On(0).Compare(Paid(1m, Swiss, new PackSize(6, PackSize.Pieces)), Paid(5m, German, new PackSize(500, PackSize.Grams))));
    }

    [Fact]
    public void SmallDifferencesAndOldPrices_SayNothing()
    {
        Assert.Null(On(0).Compare(Paid(9.60m, German), Paid(10m, Swiss)));
        Assert.Null(On(0).Compare(Paid(0.80m, German), Paid(0.95m, Swiss)));
        Assert.Null(On(0).Compare(Paid(5m, German) with { At = At.AddDays(-200) }, Paid(10m, Swiss)));
    }

    [Fact]
    public void Suggestions_StayWithinAnAllowanceTogether()
    {
        var suggested = Suggest(On(0), [Swiss, German], (5m, 10m), Line("Hackfleisch", "600 g"), Line("Rindfleisch", "600 g"), Line("Reis", "1 kg"));

        Assert.Equal(["Hackfleisch", "Reis"], suggested);
    }

    [Fact]
    public void Suggestions_LeaveTheReceiptHighEnoughForTheSlip()
    {
        // 60 euros: one line of 8 may go, the second would bring the receipt below the limit.
        Assert.Equal(["Reis"], Suggest(On(60), [German, Swiss], (8m, 4m), Line("Reis", ""), Line("Nudeln", "")));
        Assert.Equal(["Reis", "Nudeln"], Suggest(On(40), [German, Swiss], (8m, 4m), Line("Reis", ""), Line("Nudeln", "")));
    }

    private static IEnumerable<string> Suggest(FinalPrices final, IReadOnlyList<Market> trip, (decimal German, decimal Swiss) paid, params ShoppingLine[] lines) =>
        MarketSuggestions.For(
            lines, trip, new Dictionary<string, ItemProduct>(),
            lines.ToDictionary(l => ShoppingPriceStore.Key(l.Name), _ => (IReadOnlyList<PaidPrice>)[Paid(paid.German, German), Paid(paid.Swiss, Swiss)]),
            final).Select(s => s.Name);

    /// <summary>A trip on which <paramref name="euros"/> are already spent in the German shop.</summary>
    private static FinalPrices On(int euros)
    {
        List<ShoppingEntry> entries = euros == 0 ? [] : [Entry("Korb")];
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>>
        {
            [ShoppingPriceStore.Key("Korb")] = [new("KORB", "Korb", euros, German.Name, At, null, Currency.Euro)],
        };
        var count = BorderCount.Of(entries, [German], [German, Swiss], MarketCountry.Switzerland, Alone, prices, Today);
        return new FinalPrices(MarketCountry.Switzerland, [German, Swiss], count, Alone, Today);
    }

    /// <summary>One euro is one franc here, so the numbers stay readable.</summary>
    private static PaidPrice Paid(decimal amount, Market market, PackSize? pack = null) =>
        new("X", "X", amount, market.Name, At, pack, Currency.Franc) { Paid = new Money(amount, market == German ? Currency.Euro : Currency.Franc) };

    private static ShoppingEntry Entry(string name) => new("1", name, null, null, null, [], false, null, null, false);

    private static ShoppingLine Line(string name, string quantity) => new(ShoppingList.KeyOf(name), name, quantity, [], [], false, [], false);
}
