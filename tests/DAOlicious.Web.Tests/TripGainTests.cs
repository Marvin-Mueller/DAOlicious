using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Currencies;

namespace DAOlicious.Web.Tests;

/// <summary>Whether the trip pays off: cheaper goods against customs and the way (docs/features/shopping-abroad.md, stage 5).</summary>
public sealed class TripGainTests
{
    private static readonly Market German = new("de", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("ch", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly DateTimeOffset At = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly PackSize Kilo = new(1000, PackSize.Grams);

    [Fact]
    public void Saved_IsTheDifferenceToTheCheapestPriceAtHome_ForEveryPack()
    {
        var gain = Gain([Entry("Reis", 2000), Entry("Nudeln", 500)],
            Abroad("Reis", 2m, Kilo), Home("Reis", 3m, Kilo), Home("Reis", 5m, Kilo) with { Market = "Coop Demo" },
            Abroad("Nudeln", 1m, new(500, PackSize.Grams)), Home("Nudeln", 4m, Kilo));

        Assert.NotNull(gain);
        // Two kilos 1 franc cheaper each; half a kilo for 1 instead of 2.
        Assert.Equal((3m, 0m, 2, 2), (gain.Saved, gain.Customs, gain.Compared, gain.Items));
    }

    [Fact]
    public void TheWay_CountsOnlyByCar()
    {
        PaidPrice[] prices = [Abroad("Reis", 2m, Kilo), Home("Reis", 3m, Kilo), Abroad("Mehl", 1m, Kilo), Home("Mehl", 2m, Kilo)];
        ShoppingEntry[] list = [Entry("Reis", 1000), Entry("Mehl", 1000)];

        var driven = Gain(list, prices)!;
        // 36 km as the crow flies.
        Assert.InRange(driven.Km!.Value, 90, 97);
        Assert.Equal(driven.Km.Value * 0.28m, driven.Car);
        Assert.Equal(2m - TripGain.Whole(driven.Car), driven.Net);
        Assert.Equal((driven.Km, 0m, 2m), Gain(list, prices, byCar: false) is { } walked ? (walked.Km, walked.Car, walked.Net) : default);
        Assert.Null(Gain(list, prices, home: Swiss with { Lat = 0, Lon = 0 })!.Km);
    }

    [Fact]
    public void AHighReceipt_BringsTheVatBack_AndTooMuchMeatCostsDuty()
    {
        var gain = Gain([Entry("Hackfleisch", 3000), Entry("Reis", 1000)],
            Abroad("Hackfleisch", 20m, Kilo), Home("Hackfleisch", 30m, Kilo), Abroad("Reis", 2m, Kilo), Home("Reis", 3m, Kilo))!;

        // Two kilos above the one that is free, 17 francs each.
        Assert.Equal(34m, gain.Customs);
        Assert.Equal(decimal.Round(93m - (62m / 1.07m), 4), decimal.Round(gain.Saved, 4));
    }

    [Fact]
    public void AboveTheValueLimit_TheHomeVatIsDueOnEverything()
    {
        var gain = Gain([Entry("Reis", 1000), Entry("Mehl", 1000)],
            Abroad("Reis", 200m, Kilo), Home("Reis", 300m, Kilo), Abroad("Mehl", 7m, Kilo), Home("Mehl", 8m, Kilo))!;

        // The sum is in euros as paid there: converted and net.
        var euros = 207m / Rate;
        Assert.Equal(decimal.Round(euros / 1.07m * BorderRules.Default.Homes["CH"].Rate.Euro * 0.026m, 4), decimal.Round(gain.Customs, 4));
    }

    [Fact]
    public void TooFewPricesOnBothSides_SayNothing()
    {
        PaidPrice[] one = [Abroad("Reis", 2m, Kilo), Home("Reis", 3m, Kilo)];
        Assert.Null(Gain([Entry("Reis", 1000)], one));
        PaidPrice[] two = [.. one, Abroad("Mehl", 1m, Kilo), Home("Mehl", 2m, Kilo)];
        Assert.NotNull(Gain([Entry("Reis", 1000), Entry("Mehl", 1000), Entry("Salz", 500), Entry("Zucker", 500)], two));
        Assert.Null(Gain([Entry("Reis", 1000), Entry("Mehl", 1000), Entry("Salz", 500), Entry("Zucker", 500), Entry("Honig", 500)], two));
        // A pack of unknown size beside one of a kilo, and a price from last winter.
        Assert.Null(Gain([Entry("Reis", 1000), Entry("Mehl", 1000)], [.. one, Abroad("Mehl", 1m, null), Home("Mehl", 2m, Kilo)]));
        Assert.Null(Gain([Entry("Reis", 1000), Entry("Mehl", 1000)], [.. one, Abroad("Mehl", 1m, Kilo), Home("Mehl", 2m, Kilo) with { At = At.AddDays(-200) }]));
    }

    private static decimal Rate => BorderRules.Default.Homes["CH"].Rate.Euro;

    private static TripGain? Gain(ShoppingEntry[] list, params PaidPrice[] prices) => Gain(list, prices, byCar: true);

    private static TripGain? Gain(ShoppingEntry[] list, PaidPrice[] prices, bool byCar = true, Market? home = null)
    {
        Market[] markets = [German, home ?? Swiss];
        // The count reads what was really paid, the comparison the same in francs.
        var paid = ShoppingPriceStore.PerName(prices.Select(p => p.Paid is { } money ? p with { Amount = money.Amount, Currency = money.Currency, Paid = null } : p));
        var party = new BorderParty([], 1, 1);
        var count = BorderCount.Of(list, [German], markets, "CH", party, paid, Today)!;
        var final = new FinalPrices("CH", markets, count, party, Today);
        return TripGain.Of(count, final, ShoppingPriceStore.PerName(prices), markets, amount => amount, byCar);
    }

    private static ShoppingEntry Entry(string name, double grams) => new(name, name, grams, "g", null, [], false, null, null, false);

    /// <summary>Paid in euros, given in francs.</summary>
    private static PaidPrice Abroad(string name, decimal francs, PackSize? pack) =>
        new(ShoppingPriceStore.Key(name), name, francs, German.Name, At, pack, Currency.Franc) { Paid = new Money(francs / Rate, Currency.Euro) };

    private static PaidPrice Home(string name, decimal francs, PackSize? pack) =>
        new(ShoppingPriceStore.Key(name), name, francs, Swiss.Name, At, pack, Currency.Franc);
}
