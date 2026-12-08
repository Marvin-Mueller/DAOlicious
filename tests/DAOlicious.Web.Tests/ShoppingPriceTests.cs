using System.Globalization;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Note prices": typed amounts, one last price per item, kept across trips.</summary>
public sealed class ShoppingPriceTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-prices-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("2.40", "2.40")]
    [InlineData("2,40", "2.40")]
    [InlineData("3", "3")]
    [InlineData("2.–", "2")]
    [InlineData("CHF 12.95", "12.95")]
    [InlineData("1,999", "2.00")]
    [InlineData(" 0.5 € ", "0.50")]
    public void TryParse_ReadsWhatPeopleType(string text, string expected)
    {
        Assert.True(PaidPrice.TryParse(text, out var amount));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gratis")]
    [InlineData("0")]
    [InlineData("0.001")]
    [InlineData("1.234,50")]
    [InlineData("99999")]
    public void TryParse_RefusesEmptyZeroAmbiguousOrHuge(string? text) =>
        Assert.False(PaidPrice.TryParse(text, out _));

    [Fact]
    public void Note_KeepsTheLastPricePerItem_IgnoringCaseAndSpaces()
    {
        var store = Store();

        Assert.Equal(2, store.Note([("Laktosefreie Milch", "1.95"), ("Reis", "2.40"), ("Brot", "")], "Migros Bern", Now));
        Assert.Equal(1, store.Note([("laktosefreie  milch ", "2.10")], null, Now.AddDays(7)));

        var all = Store().All();
        Assert.Equal(2, all.Count);
        var milk = ShoppingPriceStore.For(all, "Laktosefreie Milch");
        Assert.NotNull(milk);
        Assert.Equal(2.10m, milk.Amount);
        Assert.Null(milk.Market);
        Assert.Equal("Migros Bern", ShoppingPriceStore.For(all, "reis")?.Market);
        Assert.Null(ShoppingPriceStore.For(all, "Brot"));
    }

    [Fact]
    public void All_PrefersThePriceOfTheTripMarket_ElseTheNewestAnywhere()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40"), ("Hafermilch", "1.95")], "Migros Bern", Now);
        _ = store.Note([("Reis", "2.80")], "Coop Bern", Now.AddDays(3));

        Assert.Equal(2.40m, ShoppingPriceStore.For(store.All("migros bern"), "Reis")?.Amount);
        Assert.Equal(2.80m, ShoppingPriceStore.For(store.All("Coop Bern"), "Reis")?.Amount);
        Assert.Equal(2.80m, ShoppingPriceStore.For(store.All(), "Reis")?.Amount);
        // No Coop price yet: the Migros one, and it says where it was paid.
        var milk = ShoppingPriceStore.For(store.All("Coop Bern"), "Hafermilch");
        Assert.Equal(("Migros Bern", 1.95m), (milk?.Market, milk?.Amount));
        Assert.Equal(2.40m + 1.95m, ShoppingPriceStore.Total(store.All("Migros Bern"), ["Reis", "Hafermilch"]).Sum);
    }

    [Fact]
    public void Elsewhere_ListsOtherMarketsNewestFirst_WithoutTheShownOne()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40"), ("Hafermilch", "1.95")], "Migros Bern", Now);
        _ = store.Note([("Reis", "2.80")], "Coop Bern", Now.AddDays(1));
        _ = store.Note([("Reis", "2.60")], "Denner", Now.AddDays(2));
        _ = store.Note([("Reis", "2.50")], null, Now.AddDays(3));

        // At Coop: Coop is shown, the others (named markets only) newest first.
        var atCoop = store.Elsewhere("coop bern");
        Assert.Equal(["Denner", "Migros Bern"], atCoop[ShoppingPriceStore.Key("Reis")].Select(p => p.Market));
        // Only one market known for oat milk: nothing to compare.
        Assert.False(atCoop.ContainsKey(ShoppingPriceStore.Key("Hafermilch")));
        // No trip market: the newest (without market) is shown, the rest capped at max.
        Assert.Equal(["Denner"], store.Elsewhere(null, max: 1)[ShoppingPriceStore.Key("Reis")].Select(p => p.Market));
        // At a market without its own price the newest anywhere is shown, so it is not repeated.
        Assert.Equal(["Denner", "Coop Bern"], store.Elsewhere("Lidl")[ShoppingPriceStore.Key("Reis")].Select(p => p.Market));
    }

    [Fact]
    public void Prefill_OnlyTheTripMarketsOwnPrice_SoSavingAtCoopNeverCopiesMigros()
    {
        var store = Store();
        _ = store.Note([("Hafermilch", "1.95")], "Migros Bern", Now);
        var prices = store.All("Coop Bern");
        var milk = ShoppingPriceStore.For(prices, "Hafermilch");

        // The list may show the Migros price as a fallback, but the form leaves the field empty.
        Assert.Null(ShoppingPriceStore.Prefill(milk, "Coop Bern"));
        Assert.Equal(1.95m, ShoppingPriceStore.Prefill(milk, "migros bern")?.Amount);
        Assert.Equal(1.95m, ShoppingPriceStore.Prefill(milk, null)?.Amount);
        Assert.Null(ShoppingPriceStore.Prefill(null, "Coop Bern"));

        // What the form posts at Coop (empty field) notes nothing for Hafermilch there.
        _ = store.Note([("Hafermilch", ShoppingPriceStore.Prefill(milk, "Coop Bern")?.Amount.ToString(CultureInfo.InvariantCulture))], "Coop Bern", Now.AddDays(1));
        Assert.Equal("Migros Bern", ShoppingPriceStore.For(Store().All("Coop Bern"), "Hafermilch")?.Market);
        _ = Assert.Single(Store().All());
    }

    [Fact]
    public void Note_ReplacesOnlyThePriceOfTheSameMarket()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40")], "Migros Bern", Now);
        _ = store.Note([("Reis", "2.80")], "Coop Bern", Now.AddDays(1));

        _ = Store().Note([("reis", "2.50")], "MIGROS BERN", Now.AddDays(2));

        var fresh = Store();
        Assert.Equal(2.50m, ShoppingPriceStore.For(fresh.All("Migros Bern"), "Reis")?.Amount);
        Assert.Equal(2.80m, ShoppingPriceStore.For(fresh.All("Coop Bern"), "Reis")?.Amount);
        _ = Assert.Single(fresh.All());
    }

    [Fact]
    public void Note_AnOlderPrice_DoesNotReplaceANewerOneOfTheSameMarket()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40")], "Coop", Now);

        // A receipt from last week: noted for other items, but today's rice price stays.
        Assert.Equal(1, store.Note([("Reis", "1.90"), ("Milch", "1.65")], "Coop", Now.AddDays(-7)));

        var all = Store().All();
        Assert.Equal(2.40m, ShoppingPriceStore.For(all, "Reis")?.Amount);
        Assert.Equal(Now.AddDays(-7), ShoppingPriceStore.For(all, "Milch")?.At);
    }

    [Fact]
    public void Note_AReceiptOfTheSameDay_CorrectsAPriceTypedLaterThatDay()
    {
        var store = Store();
        var evening = new DateTimeOffset(2026, 12, 8, 19, 30, 0, TimeSpan.Zero);
        _ = store.Note([("Reis", "2.40")], "Coop", evening);

        // The receipt is stamped at noon of the same day; it still wins over the typed price.
        Assert.Equal(1, store.Note([("Reis", "2.10")], "Coop", new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero)));

        Assert.Equal(2.10m, ShoppingPriceStore.For(Store().All(), "Reis")?.Amount);
    }

    [Fact]
    public void Note_WithNothingReadable_WritesNoFile()
    {
        var store = Store();

        Assert.Equal(0, store.Note([("Reis", "viel"), ("", "2")], null, Now));
        Assert.False(File.Exists(store.FilePath));
    }

    [Fact]
    public void Note_KeepsAtMostMaxItems_NewestFirst()
    {
        var store = Store();
        _ = store.Note(Enumerable.Range(0, ShoppingPriceStore.MaxItems).Select(i => ((string?)$"Ding {i}", (string?)"1")), null, Now);

        _ = store.Note([("Neu", "5")], null, Now.AddDays(1));

        var all = store.All();
        Assert.Equal(ShoppingPriceStore.MaxItems, all.Count);
        Assert.NotNull(ShoppingPriceStore.For(all, "Neu"));
    }

    [Fact]
    public void Total_SumsTheKnownPrices_EachItemOnce()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40"), ("Milch", "1.95")], null, Now);

        var (sum, known, items, _) = ShoppingPriceStore.Total(store.All(), ["Reis", "reis ", "Milch", "Brot"]);

        Assert.Equal(4.35m, sum);
        Assert.Equal(2, known);
        Assert.Equal(3, items);
    }

    [Fact]
    public void Total_AtATripMarket_CountsThePricesFromOtherMarkets()
    {
        var store = Store();
        _ = store.Note([("Reis", "2.40"), ("Hafermilch", "1.95"), ("Brot", "3.10")], "Migros Bern", Now);
        _ = store.Note([("Reis", "2.80")], "Coop Bern", Now.AddDays(1));

        var atCoop = ShoppingPriceStore.Total(store.All("Coop Bern"), ["Reis", "Hafermilch", "Kerzen"], "coop bern");
        var (_, _, _, elsewhereWithoutMarket) = ShoppingPriceStore.Total(store.All(), ["Reis", "Hafermilch"]);

        Assert.Equal((2.80m + 1.95m, 2, 3, 1), atCoop);
        Assert.Equal(0, elsewhereWithoutMarket);
    }

    private ShoppingPriceStore Store() => new(Path.Combine(_dir, ShoppingPriceStore.FileName));
}
