using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Tests;

/// <summary>Shopping abroad (docs/plans/shopping-abroad.md): country of a market, allowances, export slip.</summary>
public sealed class BorderCountTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 25);
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
    private static readonly Market German = Shop("de", "edeka", "79761 Waldshut-Tiengen", 47.62, 8.21);
    private static readonly Market Swiss = Shop("ch", "migros", "8000 Zürich", 47.38, 8.54);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-border-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Market Shop(string id, string chain, string address, double lat, double lon) =>
        new(id, chain, $"Markt {id}", address, "", lat, lon, null);

    private static ShoppingEntry Line(string name, double? amount = null, string? unit = null, string? market = null, string? department = null) =>
        new(name, name, amount, unit, null, [], false, null, null, false, Department: department, MarketId: market);

    private static BorderParty Party(int count = 1, int? grown = null) => new([], count, grown ?? count);

    private static BorderCount? Count(IReadOnlyList<ShoppingEntry> entries, Market? trip = null, BorderParty? party = null,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>>? prices = null, DateOnly? today = null) =>
        BorderCount.Of(entries, [trip ?? German], [German, Swiss], "CH", party ?? Party(),
            prices ?? new Dictionary<string, IReadOnlyList<PaidPrice>>(), today ?? Today);

    private static AllowanceUse Use(BorderCount? count, string key) => Assert.Single(count!.Uses, u => u.Group.Key == key);

    [Theory]
    [InlineData("edeka", "", 0, 0, "DE")]
    [InlineData("migros", "", 0, 0, "CH")]
    [InlineData("dm", "Beispielgasse 3, 8000 Zürich", 47.38, 8.54, "CH")]
    [InlineData("aldi", "Musterweg 12, 79618 Rheinfelden", 47.56, 7.79, "DE")]
    [InlineData("lidl", "78462 Konstanz", 47.66, 9.17, "DE")]
    [InlineData("lidl", "68300 Saint-Louis", 47.59, 7.56, "FR")]
    [InlineData("lidl", "22100 Como", 45.81, 9.08, "IT")]
    [InlineData("spar", "6900 Bregenz", 47.50, 9.74, "AT")]
    [InlineData("spar", "7000 Chur", 46.85, 9.53, "CH")]
    [InlineData("own", "79761 Waldshut", 0, 0, null)]
    [InlineData("coop", "Hauptstrasse 1200", 47.4, 8.5, null)]
    [InlineData("coop", "", 47.4, 8.5, null)]
    public void TheCountryOfAMarket_IsWorkedOut_OrLeftOpen(string chain, string address, double lat, double lon, string? country)
    {
        Assert.Equal(country, MarketCountry.Of(Shop("x", chain, address, lat, lon)));
    }

    [Fact]
    public void Home_FollowsTheSwissLanguage_OrTheMarkets()
    {
        Assert.Equal("CH", MarketCountry.Home(UiLanguage.Zurich, []));
        Assert.Equal("CH", MarketCountry.Home(UiLanguage.German, [German, Swiss]));
        Assert.Null(MarketCountry.Home(UiLanguage.German, [German]));
        Assert.Null(MarketCountry.Home(UiLanguage.German, [German, German with { Id = "2" }, Swiss]));
        Assert.Null(MarketCountry.Home(UiLanguage.English, []));
    }

    [Theory]
    [InlineData("Rinderhackfleisch", "meat")]
    [InlineData("1 kg Hackfleisch", "meat")]
    [InlineData("Pouletbrust", "meat")]
    [InlineData("Speckwürfel", "meat")]
    [InlineData("Zimtrinde", null)]
    [InlineData("Rinderbrühe", null)]
    [InlineData("Hirschragout", null)]
    [InlineData("Lachsfilet", null)]
    [InlineData("Hackfleisch (vegan)", null)]
    [InlineData("Hühnereier", null)]
    [InlineData("Butter", "butter")]
    [InlineData("Schlagsahne, laktosefrei", "butter")]
    [InlineData("Erdnussbutter", null)]
    [InlineData("Buttermilch", null)]
    [InlineData("Rahmspinat", null)]
    [InlineData("Hafersahne", null)]
    [InlineData("Olivenöl", "oil")]
    [InlineData("Thunfisch in Olivenöl", null)]
    [InlineData("Weisswein", "wine")]
    [InlineData("Weissweinessig", null)]
    [InlineData("Bier, alkoholfrei", null)]
    [InlineData("Rum", "spirits")]
    [InlineData("Karotten", null)]
    public void AnItem_BelongsToAtMostOneAllowance(string name, string? group)
    {
        Assert.Equal(group, BorderRules.Default.Homes["CH"].Groups.FirstOrDefault(g => g.Holds(name, null))?.Key);
    }

    [Fact]
    public void TheMeatCounter_CountsAsMeat_ButFishDoesNot()
    {
        var meat = BorderRules.Default.Homes["CH"].Groups[0];

        Assert.True(meat.Holds("Tafelspitz", "meat-fish"));
        Assert.False(meat.Holds("Zanderfilet", "meat-fish"));
        Assert.False(meat.Holds("Rehrücken", "meat-fish"));
    }

    [Fact]
    public void AtHome_OrWithoutAKnownHome_NothingIsShown()
    {
        ShoppingEntry[] list = [Line("Hackfleisch", 500, "g")];

        Assert.Null(Count(list, Swiss));
        Assert.Null(BorderCount.Of(list, [German], [German], null, Party(), new Dictionary<string, IReadOnlyList<PaidPrice>>(), Today));
        Assert.Null(BorderCount.Of(list, [], [German], "CH", Party(), new Dictionary<string, IReadOnlyList<PaidPrice>>(), Today));
    }

    [Fact]
    public void Amounts_AddUp_AgainstTheLimitOfEveryoneWhoComesAlong()
    {
        ShoppingEntry[] list =
        [
            Line("Rinderhackfleisch", 800, "g"), Line("1 kg Pouletbrust"), Line("Bratwurst", 4, null),
            Line("Schinken", 300, "g", market: "ch"), Line("Olivenöl", 1, "l") with { Done = true },
        ];

        var meat = Use(Count(list), "meat");
        Assert.Equal((1.8m, 1m, 0.8m, 3, 1), (meat.Amount, meat.Limit, meat.Over, meat.Lines, meat.Unweighed));
        Assert.Equal(0m, Use(Count(list, party: Party(2)), "meat").Over);
        Assert.Equal(1m, Use(Count(list), "oil").Amount);
    }

    [Fact]
    public void ALineForAMarketAbroad_Counts_WhileTheTripIsAtHome()
    {
        var count = Count([Line("Butter", 500, "g", market: "de"), Line("Rahm", 1, "l")], Swiss);

        Assert.Equal(0.5m, Use(count, "butter").Amount);
        Assert.NotNull(count!.Slip);
    }

    private static Dictionary<string, IReadOnlyList<PaidPrice>> Paid(decimal oil, Market shop) => new()
    {
        ["BUTTER"] = [new("BUTTER", "Butter", 9m, Swiss.Name, Now), new("BUTTER", "Butter", 3m, German.Name, Now)],
        ["OLIVENÖL"] = [new("OLIVENÖL", "Olivenöl", oil, shop.Name, Now)],
    };

    [Fact]
    public void ThePrice_UsesOnlyPricesOfThatMarket_AndTheSlipEndsWithItsRule()
    {
        ShoppingEntry[] list = [Line("Butter"), Line("Olivenöl")];

        var value = Count(list, prices: Paid(35m, German))!.Value!;
        Assert.Equal((38m, 0, 50m), (value.Sum, value.Unpriced, value.SlipOver));
        Assert.Equal((3m, 1), (Count(list, prices: Paid(35m, Swiss))!.Value!.Sum, Count(list, prices: Paid(35m, Swiss))!.Value!.Unpriced));
        Assert.Null(Count(list)!.Value);

        var after = Count(list, prices: Paid(35m, German), today: new DateOnly(2029, 1, 1))!;
        Assert.Null(after.Slip);
        Assert.Null(after.Value!.SlipOver);
    }

    [Theory]
    [InlineData(47, 1, ValueZone.Plain)]
    [InlineData(47.01, 1, ValueZone.Slip)]
    [InlineData(160, 1, ValueZone.Slip)]
    [InlineData(175, 1, ValueZone.Declare)]
    [InlineData(175, 2, ValueZone.Slip)]
    [InlineData(350, 2, ValueZone.Declare)]
    public void TheZone_FollowsTheSlip_AndTheValueLimitOfEveryoneAlong(decimal oil, int people, ValueZone zone)
    {
        var value = Count([Line("Butter"), Line("Olivenöl")], party: Party(people), prices: Paid(oil, German))!.Value!;

        Assert.Equal(zone, value.Zone);
        Assert.Equal(150m * people, value.FreeAtHome);
        Assert.InRange(value.At(value.Sum), 1, 100);
    }

    [Fact]
    public void SeveralShopsAbroad_ShareTheValueLimit_ButNoReceipt()
    {
        var other = German with { Id = "de2", Name = "Markt de2" };
        var prices = Paid(100m, German);
        prices["BUTTER"] = [new("BUTTER", "Butter", 90m, other.Name, Now)];

        var value = BorderCount.Of([Line("Olivenöl"), Line("Butter", market: "de2")], [German, other], [German, other, Swiss], "CH", Party(), prices, Today)!.Value!;

        Assert.Equal((190m, null, ValueZone.Declare), (value.Sum, value.SlipOver, value.Zone));
    }

    [Fact]
    public void WhoComesAlong_IsTheSplitInTheShop_UntilSomeoneChoosesLater()
    {
        PersonProfile[] people =
        [
            new("a", "Alex", IntoleranceSettings.Default), new("b", "Bo", IntoleranceSettings.Default),
            new("c", "Cleo", IntoleranceSettings.Default) { AgeGroup = AgeGroup.School },
        ];
        var split = new ShoppingTogether(Now, [new ShoppingPart("a", []), new ShoppingPart("b", [])]);
        var chosen = new BorderTrip(["a", "c", "gone"], 1, Now.AddMinutes(-5));

        Assert.Equal(["a", "b", "c"], BorderParty.Of(BorderTrip.None, null, people).PersonIds);
        Assert.Equal((1, 1), (BorderParty.Of(BorderTrip.None, null, []).Count, BorderParty.Of(BorderTrip.None, null, []).Grown));
        Assert.Equal(["a", "b"], BorderParty.Of(chosen, split, people).PersonIds);
        var later = BorderParty.Of(chosen with { ChosenAt = Now.AddMinutes(1) }, split, people);
        Assert.Equal((3, 1), (later.Count, later.Grown));
    }

    [Fact]
    public void TheTrip_IsKeptInTheHouseholdsFolder()
    {
        var store = new BorderTripStore(new HouseholdFolder(_dir));
        store.Choose(["a", "a"], 99, Now);
        store.Hide(true);

        var read = new BorderTripStore(new HouseholdFolder(_dir)).Get();
        Assert.Equal(["a"], read.Persons);
        Assert.Equal((BorderTripStore.MaxOthers, true), (read.Others, read.Hidden));
        Assert.Contains(BorderTripStore.FileName, DataFiles.NextToProfiles);
    }

    [Fact]
    public void EveryRule_NamesAnOfficialPage()
    {
        foreach (var home in BorderRules.Default.Homes.Values)
        {
            Assert.All([home.Source, home.ValueSource, home.Rate.Source, .. home.Slips.Values.Select(s => s.Source)], s => Assert.Equal("https", s.Scheme));
            Assert.All(home.Groups, g => Assert.True(g.PerPerson > 0 && g.Duty > 0));
        }
    }
}
