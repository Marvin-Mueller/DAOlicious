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
        // Of 60 euros one line of 8 may go, the second would bring the receipt below the limit.
        Assert.Equal(["Reis"], Suggest(On(44, ("Reis", 8, null), ("Nudeln", 8, null)), [German, Swiss], (8m, 4m), Line("Reis", ""), Line("Nudeln", "")));
        Assert.Equal(["Reis", "Nudeln"], Suggest(On(24, ("Reis", 8, null), ("Nudeln", 8, null)), [German, Swiss], (8m, 4m), Line("Reis", ""), Line("Nudeln", "")));
    }

    [Fact]
    public void ALine_LeavesTheReceipt_WithAllItsPacks()
    {
        // 36 euros and three packs of 8: without them the slip would be gone.
        var final = On(36, ("Reis", 8, 3));

        Assert.Empty(Suggest(final, [German, Swiss], (8m, 4m), Line("Reis", "3 kg")));
        Assert.Equal(["Reis"], Suggest(On(52, ("Reis", 8, 1)), [German, Swiss], (8m, 4m), Line("Reis", "1 kg")));
    }

    [Theory]
    [InlineData("1 kg + 200 g", false)]
    [InlineData("800 g + 200 g", true)]
    [InlineData("1 kg + 2 Stk", true)]
    public void AmountsInSeveralUnits_AddUpForTheAllowance(string quantity, bool fits) =>
        Assert.Equal(fits, Suggest(On(0), [Swiss, German], (5m, 10m), Line("Hackfleisch", quantity)).Any());

    [Fact]
    public void AUsualProduct_UsesTheAllowanceToo()
    {
        var mince = Line("Hackfleisch", "900 g");
        var products = new Dictionary<string, ItemProduct> { [mince.Key] = new("HACKFLEISCH", "Hack", German.Name, At) };
        var beef = Line("Rindfleisch", "600 g");
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(beef.Name)] = [Paid(5m, German), Paid(10m, Swiss)] };

        Assert.Equal("Hackfleisch", Assert.Single(MarketSuggestions.For([mince, beef], [Swiss, German], products, prices, On(0))).Name);
        Assert.Equal(2, MarketSuggestions.For([mince, beef with { Quantity = "100 g" }], [Swiss, German], products, prices, On(0)).Count);
    }

    [Fact]
    public void WithoutRoomInTheAllowance_NoPriceAbroadIsCheaper()
    {
        var full = On(0, ("Hackfleisch 1 kg", 0, null));
        var beef = Line("Rindfleisch", "500 g");

        Assert.Null(full.Compare(beef, Paid(18m, German), Paid(25m, Swiss)));
        Assert.NotNull(full.Compare(beef, Paid(18m, Swiss), Paid(25m, German)));
        Assert.NotNull(full.Compare(Line("Reis", "500 g"), Paid(18m, German), Paid(25m, Swiss)));
        Assert.NotNull(On(0).Compare(beef, Paid(18m, German), Paid(25m, Swiss)));
        // Already on the list for the German shop: its kilogram is in the count and fits.
        Assert.NotNull(full.Compare(Line("Hackfleisch 1 kg", ""), Paid(18m, German), Paid(25m, Swiss)));
        // The shop is no favourite any more: euros are still from across the border.
        Assert.Null(full.Compare(beef, Paid(18m, German) with { Market = "gone" }, Paid(25m, Swiss)));
    }

    [Fact]
    public void NothingTakesTheTripOverTheValueLimit()
    {
        // One person: 150 francs are about 173 euros with the German VAT.
        ShoppingLine rice = Line("Reis", ""), pasta = Line("Nudeln", "");
        Assert.Empty(Suggest(On(170), [Swiss, German], (8m, 10m), rice, pasta));
        Assert.Equal(["Reis"], Suggest(On(160), [Swiss, German], (8m, 10m), rice, pasta));
        Assert.Equal(["Reis", "Nudeln"], Suggest(On(150), [Swiss, German], (8m, 10m), rice, pasta));
        // Two packs of a kilogram.
        Assert.Null(On(160).Compare(Line("Reis", "2 kg"), Paid(8m, German, new PackSize(1000, PackSize.Grams)), Paid(10m, Swiss)));
        Assert.NotNull(On(160).Compare(rice, Paid(8m, German), Paid(10m, Swiss)));
        // The first line abroad alone can be too much.
        Assert.Empty(Suggest(On(0), [Swiss, German], (180m, 250m), rice));
        // Above it the VAT is due anyway and part of the comparison.
        Assert.Equal(["Reis", "Nudeln"], Suggest(On(300), [Swiss, German], (8m, 10m), rice, pasta));
    }

    [Fact]
    public void TheValueLimit_CountsWhatAUsualProductCosts()
    {
        var rice = Line("Reis", "");
        var products = new Dictionary<string, ItemProduct> { [rice.Key] = new("REIS", "Demo", German.Name, At) };
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(rice.Name)] = [Paid(8m, German)] };

        Assert.Empty(MarketSuggestions.For([rice], [Swiss, German], products, prices, On(170)));
        _ = Assert.Single(MarketSuggestions.For([rice], [Swiss, German], products, prices, On(160)));
    }

    [Theory]
    [InlineData("Eier", "24", 6, PackSize.Pieces)]
    [InlineData("3 kg Reis", "", 500, PackSize.Grams)]
    public void ALineCosts_AsManyPacksAsItNeeds(string name, string quantity, int size, string unit)
    {
        var line = Line(name, quantity);
        var pack = new PackSize(size, unit);
        var packs = name == "Eier" ? 4 : 6;

        Assert.Equal(3m * packs, FinalPrices.CostOf(line, Paid(3m, German, pack)));
        Assert.Null(On(174 - (3 * packs)).Compare(line, Paid(3m, German, pack), Paid(5m, Swiss, pack)));
        Assert.NotNull(On(173 - (3 * packs)).Compare(line, Paid(3m, German, pack), Paid(5m, Swiss, pack)));
    }

    [Fact]
    public void AnAmountInTheName_CountsItsPacksInTheSum()
    {
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>>
        {
            [ShoppingPriceStore.Key("3 kg Reis")] = [new("X", "3 kg Reis", 3m, German.Name, At, new PackSize(500, PackSize.Grams), Currency.Euro)],
        };

        Assert.Equal(18m, BorderCount.Of([Entry("3 kg Reis")], [German], [German, Swiss], MarketCountry.Switzerland, Alone, prices, Today)?.Value?.Sum);
    }

    [Fact]
    public void ALinePlannedAbroadOffTheTrip_IsNotCountedTwice()
    {
        var other = new Market("d2", "rewe", "Rewe Demo", "79761 Waldshut", "", 47.62, 8.21, null);
        var meat = Line("Hackfleisch 1 kg", "") with { MarketId = other.Id };
        var final = Planned(other, meat.Name, 30);

        // 170 with this line at 30: at 20 it is 160, and its kilogram of meat is counted already.
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(meat.Name)] = [Paid(20m, German)] };
        Assert.Equal(German, Assert.Single(MarketSuggestions.For([meat], [Swiss, German], new Dictionary<string, ItemProduct>(), prices, final)).Market);
    }

    [Fact]
    public void ALineAlreadyAbroad_MayNotCostMoreThanTheLimitElsewhere()
    {
        var other = new Market("d2", "rewe", "Rewe Demo", "79761 Waldshut", "", 47.62, 8.21, null);
        var rice = Line("Reis", "500 g") with { MarketId = other.Id };
        var final = Planned(other, rice.Name, 2);
        PaidPrice small = Paid(2m, other, new PackSize(500, PackSize.Grams)), large = Paid(12m, German, new PackSize(5000, PackSize.Grams));

        Assert.Null(final.Compare(rice, large, small)); // 170 - 2 + 12
        Assert.NotNull(final.Compare(rice, large with { Amount = 5m, Paid = new Money(5m, Currency.Euro) }, small));
    }

    /// <summary>170 euros abroad: a basket in the German shop and one line of <paramref name="cost"/> planned at another.</summary>
    private static FinalPrices Planned(Market other, string name, int cost)
    {
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>>
        {
            [ShoppingPriceStore.Key("Korb")] = [new("X", "Korb", 170 - cost, German.Name, At, null, Currency.Euro)],
            [ShoppingPriceStore.Key(name)] = [new("X", name, cost, other.Name, At, null, Currency.Euro)],
        };
        var count = BorderCount.Of(
            [Entry("Korb"), Entry(name) with { MarketId = other.Id }], [German], [German, other, Swiss], MarketCountry.Switzerland, Alone, prices, Today);
        return new FinalPrices(MarketCountry.Switzerland, [German, other, Swiss], count, Alone, Today);
    }

    [Fact]
    public void TheSlipThatCounts_IsTheOneOfAnyShopOnTheList()
    {
        var french = new Market("fr", "", "Demo Alsace", "68300 Saint-Louis", "", 47.59, 7.56, null);

        Assert.Null(On(40).Refunding);
        Assert.Null(On(300, french).Refunding);
        Assert.Equal(7, On(60).Refunding?.Vat);
    }

    [Fact]
    public void AShopAbroadWithoutASlipRule_StillGetsTheHomeVat()
    {
        var french = new Market("fr", "", "Demo Alsace", "68300 Saint-Louis", "", 47.59, 7.56, null);
        var final = On(300, french);

        var gap = final.Compare(Paid(10m, french), Paid(20m, Swiss));

        Assert.Equal((10.26m, false, true), (gap?.There, gap?.Refund, gap?.HomeVat));
    }

    [Fact]
    public void WhereALimitRefusesTheCheapest_TheNextOneIsSuggested()
    {
        var coop = new Market("co", "coop", "Coop Demo", "8000 Zürich", "", 47.38, 8.54, null);
        var line = Line("Hackfleisch", "1.2 kg");
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(line.Name)] = [Paid(10m, Swiss), Paid(8m, coop), Paid(6m, German)] };

        var suggestion = Assert.Single(MarketSuggestions.For([line], [Swiss, coop, German], new Dictionary<string, ItemProduct>(), prices, On(0)));

        Assert.Equal((coop, 20), (suggestion.Market, suggestion.Gap?.Percent));
    }

    [Theory]
    [InlineData(45, "Nudeln")] // the one that is enough and costs least
    [InlineData(41, "Reis")]
    [InlineData(38, "Reis,Nudeln")] // only together
    [InlineData(20, "")] // no "almost"
    [InlineData(60, "")] // high enough already
    public void WhereALittleIsMissingForTheSlip_TheFewestLinesMove(int euros, string names) =>
        Assert.Equal(names, string.Join(',', SuggestForTheSlip(On(euros), 10m, 7m)));

    [Fact]
    public void WhatWasTickedThere_IsNoStartForANewReceipt()
    {
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key("Korb")] = [new("X", "Korb", 45m, German.Name, At, null, Currency.Euro)] };
        var ticked = Entry("Korb") with { Done = true, DoneAt = new DateTimeOffset(Today, new TimeOnly(9, 0), TimeSpan.Zero), BoughtAt = German.Id };
        var count = BorderCount.Of([ticked], [German], [German, Swiss], MarketCountry.Switzerland, Alone, prices, Today);
        Assert.Equal(45m, count!.Sums[German.Id]);

        Assert.Empty(SuggestForTheSlip(new FinalPrices(MarketCountry.Switzerland, [German, Swiss], count, Alone, Today), 10m, 7m));
    }

    [Fact]
    public void ForTheSlip_NothingMovesThatIsCheaperHere_OrBoughtElsewhereAsARule()
    {
        Assert.Empty(SuggestForTheSlip(On(45), 10m, 7m, here: 6m));
        Assert.Empty(SuggestForTheSlip(On(36), 7m, 7m)); // not even together is it enough
        Assert.Equal(["Reis"], SuggestForTheSlip(On(45), 10m, 7m, usual: "Nudeln"));
    }

    private static IEnumerable<string> SuggestForTheSlip(FinalPrices final, decimal rice, decimal noodles, decimal? here = null, string? usual = null)
    {
        ShoppingLine[] lines = [Line("Reis", ""), Line("Nudeln", "")];
        var products = new Dictionary<string, ItemProduct>();
        if (usual is not null)
        {
            products[ShoppingList.KeyOf(usual)] = new ItemProduct(ShoppingList.KeyOf(usual), "Hausmarke", "Bioladen", At);
        }

        IReadOnlyList<PaidPrice> Offers(decimal there)
        {
            return here is { } amount ? [Paid(there, German), Paid(amount, Swiss)] : [Paid(there, German)];
        }

        var suggestions = MarketSuggestions.For(
            lines, [Swiss, German], products,
            new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key("Reis")] = Offers(rice), [ShoppingPriceStore.Key("Nudeln")] = Offers(noodles) }, final);
        Assert.All(suggestions, s => Assert.Equal((MarketSuggestionReason.Slip, German, 50m), (s.Reason, s.Market, s.Over)));
        return suggestions.Select(s => string.Join(',', s.Names.Split(", ")));
    }

    [Fact]
    public void TwoShopsOfOneName_KeepTheirOwnPrices()
    {
        var swissLidl = new Market("lc", "lidl", "Lidl", "8000 Zürich", "", 47.38, 8.54, null);
        var germanLidl = new Market("ld", "lidl", "Lidl", "79761 Waldshut", "", 47.62, 8.21, null);
        var line = Line("Reis", "");
        PaidPrice inGermany = Paid(1.50m, germanLidl) with { Paid = new Money(1.50m, Currency.Euro) }, inSwitzerland = Paid(2.90m, swissLidl) with { At = At.AddDays(-1) };
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(line.Name)] = [inGermany, Paid(3m, Swiss), inSwitzerland] };

        Assert.Empty(MarketSuggestions.For([line], [Swiss, swissLidl], new Dictionary<string, ItemProduct>(), prices));
        Assert.Equal(2.90m, ShoppingPriceStore.Last([inGermany, inSwitzerland], "Lidl", Currency.Franc)["X"].Amount);
        Assert.Equal([1.50m], ShoppingPriceStore.Others([inGermany, inSwitzerland], "Lidl", money: Currency.Franc)["X"].Select(p => p.Amount));
        Assert.Equal((1.50m, 1), Elsewhere([inGermany]));

        static (decimal, int) Elsewhere(IEnumerable<PaidPrice> paid)
        {
            var (sum, _, _, elsewhere) = ShoppingPriceStore.Total(ShoppingPriceStore.Last(paid, "Lidl", Currency.Franc), ["X"], "Lidl", Currency.Franc);
            return (sum, elsewhere);
        }
    }

    private static IEnumerable<string> Suggest(FinalPrices final, IReadOnlyList<Market> trip, (decimal German, decimal Swiss) paid, params ShoppingLine[] lines) =>
        MarketSuggestions.For(
            lines, trip, new Dictionary<string, ItemProduct>(),
            lines.ToDictionary(l => ShoppingPriceStore.Key(l.Name), _ => (IReadOnlyList<PaidPrice>)[Paid(paid.German, German), Paid(paid.Swiss, Swiss)]),
            final).Select(s => s.Name);

    /// <summary>A trip on which <paramref name="euros"/> are already spent in the German shop, beside <paramref name="lines"/> with their price and kilograms.</summary>
    private static FinalPrices On(int euros, params (string Name, int Price, int? Kilos)[] lines) => On(euros, German, lines);

    private static FinalPrices On(int euros, Market shop, params (string Name, int Price, int? Kilos)[] lines)
    {
        (string Name, int Price, int? Kilos)[] all = euros == 0 ? lines : [("Korb", euros, null), .. lines];
        var prices = all.Where(l => l.Price > 0).ToDictionary(
            l => ShoppingPriceStore.Key(l.Name),
            l => (IReadOnlyList<PaidPrice>)[new("X", l.Name, l.Price, shop.Name, At, l.Kilos is null ? null : new PackSize(1000, PackSize.Grams), Currency.Euro)]);
        var count = BorderCount.Of(
            [.. all.Select(l => Entry(l.Name) with { Amount = l.Kilos, Unit = l.Kilos is null ? null : "kg" })],
            [shop], [shop, Swiss], MarketCountry.Switzerland, Alone, prices, Today);
        return new FinalPrices(MarketCountry.Switzerland, [German, shop, Swiss], count, Alone, Today);
    }

    /// <summary>One euro is one franc here, so the numbers stay readable.</summary>
    private static PaidPrice Paid(decimal amount, Market market, PackSize? pack = null) =>
        new("X", "X", amount, market.Name, At, pack, Currency.Franc) { Paid = new Money(amount, MarketCountry.Currency(market)!) };

    private static ShoppingEntry Entry(string name) => new("1", name, null, null, null, [], false, null, null, false);

    private static ShoppingLine Line(string name, string quantity) => new(ShoppingList.KeyOf(name), name, quantity, [], [], false, [], false);
}
