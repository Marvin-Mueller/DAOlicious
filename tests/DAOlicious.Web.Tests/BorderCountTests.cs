using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Tests;

/// <summary>Shopping abroad (docs/features/shopping-abroad.md): country of a market, allowances, export slip.</summary>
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

    private static readonly Dictionary<string, IReadOnlyList<PaidPrice>> NoPrices = [];

    private static BorderParty Party(int count = 1, int? grown = null) => new([], count, grown ?? count);

    private static BorderCount? Count(IReadOnlyList<ShoppingEntry> entries, Market? trip = null, BorderParty? party = null,
        IReadOnlyDictionary<string, IReadOnlyList<PaidPrice>>? prices = null, DateOnly? today = null) =>
        BorderCount.Of(entries, [trip ?? German], [German, Swiss], "CH", party ?? Party(),
            prices ?? new Dictionary<string, IReadOnlyList<PaidPrice>>(), today ?? Today);

    private static AllowanceUse Use(BorderCount? count, string key) => Assert.Single(count!.Uses, u => u.Group.Key == key);

    [Theory]
    [InlineData("edeka", "", 0, 0, "DE")]
    [InlineData("rossmann", "Beispielplatz 1, 6020 Emmenbrücke", 47.08, 8.28, "CH")]
    [InlineData("rossmann", "", 0, 0, null)]
    [InlineData("migros", "Rue Exemple 2, 74100 Annemasse", 46.19, 6.23, "FR")]
    [InlineData("rewe", "Beispielweg 4, 50667 Köln", 50.94, 6.96, "DE")]
    [InlineData("rewe", "Beispielweg 4, 67655 Kaiserslautern", 49.44, 7.77, "DE")]
    [InlineData("own", "67655 Kaiserslautern", 49.44, 7.77, "DE")]
    [InlineData("own", "1011 Amsterdam", 52.37, 4.90, null)]
    [InlineData("own", "57100 Thionville", 49.36, 6.17, "FR")]
    [InlineData("own", "67000 Strasbourg", 48.58, 7.75, "FR")]
    [InlineData("own", "D-79761 Waldshut", 47.62, 8.21, "DE")]
    [InlineData("own", "CH-8000 Zürich", 47.38, 8.54, "CH")]
    [InlineData("own", "Via Esempio 3, 6900 Lugano", 0, 0, null)]
    [InlineData("own", "Via Esempio 3, 6900 Lugano", 46.0, 8.95, "CH")]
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
    [InlineData("Poulet-Knusperli", "meat")]
    [InlineData("Fischknusperli", null)]
    [InlineData("Backhendl", "meat")]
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
    [InlineData("Peanut Butter", null)]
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
    [InlineData("Suppenhuhn", "meat")]
    [InlineData("Suppenfleisch", "meat")]
    [InlineData("Hühnersuppe", null)]
    [InlineData("Lachsschinken", "meat")]
    [InlineData("Merguez", "meat")]
    [InlineData("Roastbeef 1 kg", "meat")]
    [InlineData("Braten 1,5 kg", "meat")]
    [InlineData("Tatar 200 g", "meat")]
    [InlineData("Kassler", "meat")]
    [InlineData("Salsiccia", "meat")]
    [InlineData("Rippenstück", "meat")]
    [InlineData("Lachstatar", null)]
    [InlineData("Rindstatar", "meat")]
    [InlineData("Randentatar", null)]
    [InlineData("Avocado-Tatar", null)]
    [InlineData("Corned Beef", "meat")]
    [InlineData("Beyond Beef", null)]
    [InlineData("Planted Chicken", null)]
    [InlineData("Nussbraten", null)]
    [InlineData("Öl zum Braten", "oil")]
    [InlineData("Öl zum Anbraten", "oil")]
    [InlineData("Öl zum scharfen Anbraten", "oil")]
    [InlineData("Öl zum scharfen Braten", "oil")]
    [InlineData("Öl fürs Braten", "oil")]
    [InlineData("Butter zum Anbraten", "butter")]
    [InlineData("Rinderbraten", "meat")]
    [InlineData("Braten 1 kg", "meat")]
    [InlineData("Spareribs", "meat")]
    [InlineData("Rippli", "meat")]
    [InlineData("Pulled Pork", "meat")]
    [InlineData("Chicken Wings", "meat")]
    [InlineData("Schlagobers 1 l", "butter")]
    [InlineData("Schweinelachse", "meat")]
    [InlineData("Lammlachs", "meat")]
    [InlineData("Lachs mit Speck", null)]
    [InlineData("Kabeljausteak", null)]
    [InlineData("Hackfleisch mit Suppengemüse", "meat")]
    [InlineData("Haehnchenbrust", "meat")]
    [InlineData("Entrecôte", "meat")]
    [InlineData("Schweineschmalz", "oil")]
    [InlineData("Hackfleisch 20% Fett", "meat")]
    [InlineData("Quark 20% Fett", null)]
    [InlineData("Quark halbfett", null)]
    [InlineData("Bratfett", "oil")]
    [InlineData("1,5 kg Hackfleisch", "meat")]
    [InlineData("1,5 kg Butter", "butter")]
    [InlineData("1,5 l Olivenöl", "oil")]
    [InlineData("0,75 l Rotwein", "wine")]
    [InlineData("12 x 0,5 l Bier", "wine")]
    [InlineData("0,7 l Wodka", "spirits")]
    [InlineData("500 g, Hackfleisch", "meat")]
    [InlineData("½ Kilo Hackfleisch", "meat")]
    [InlineData("Selleriesteak", null)]
    [InlineData("Veggie-Schnitzel 400 g", null)]
    [InlineData("Veggie-Hack 700 g", null)]
    [InlineData("Käseschnitzel", null)]
    [InlineData("Speckbohnen", null)]
    [InlineData("Katzenfutter Huhn", null)]
    [InlineData("Hackbällchen", "meat")]
    [InlineData("Cipollata", "meat")]
    public void AnItem_BelongsToAtMostOneAllowance(string name, string? group)
    {
        Assert.Equal(group, BorderRules.Default.Homes["CH"].Groups.FirstOrDefault(g => g.Holds(name, null))?.Key);
    }

    [Fact]
    public void TheMeatCounter_CountsAsMeat_ButFishDoesNot()
    {
        var meat = BorderRules.Default.Homes["CH"].Groups[0];

        Assert.True(meat.Holds("Tafelspitz", "meat-fish"));
        Assert.True(meat.Holds("Tafelspitz mit Gemüse", "meat-fish"));
        Assert.False(meat.Holds("Zanderfilet", "meat-fish"));
        Assert.False(meat.Holds("Rehrücken", "meat-fish"));
    }

    /// <summary>
    /// The fish exceptions are a copy of what the ingest knows. A new stem there turns up here: a fish goes
    /// to "exceptHead" of the meat group, a meat to this list.
    /// </summary>
    [Fact]
    public void EveryFishOfTheDepartments_IsNoMeat()
    {
        string[] meat =
        [
            "~paniertes", "~nuggets", "haehnchennugget", "huehnernugget", "pouletnugget", "haehnchenstreifen", "pouletstreifen", "cordon bleu",
            "fleisch", "hackfleisch", "rindfleisch", "schweinefleisch", "kalbfleisch", "lammfleisch", "rind", "kalb", "lamm", "schwein", "huhn",
            "haehnchen", "pouletbrust", "poulet", "pute", "truthahn", "ente", "brust", "keule", "schenkel", "filet", "steak", "schnitzel",
            "geschnetzeltes", "gulasch", "hack", "wurst", "bratwurst", "speck", "schinken", "salami", "chorizo", "chicken", "beef", "pork",
            "bacon", "ham", "wuerstchen", "wuerste", "wienerli", "cervelat", "aufschnitt", "backhendl",
        ];
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "ingest", "daolicious_ingest", "departments.json")));
        var stems = file.RootElement.GetProperty("stems").GetProperty("meat-fish").EnumerateArray().Select(e => e.GetString()!);
        var group = BorderRules.Default.Homes["CH"].Groups[0];

        var counted = stems.Where(s => group.Holds(s.TrimStart('~', '='), "meat-fish"));

        // Said alone they may be of a fish or a vegetable: they count only in the meat department.
        Assert.Equal(["~paniertes", "~nuggets", "brust", "keule", "schenkel", "filet"], meat.Where(s => !group.Holds(s.TrimStart('~'), null)));
        Assert.Equal([], counted.Except(meat).Where(s => !s.EndsWith("medaillon", StringComparison.Ordinal) && !s.EndsWith("ragout", StringComparison.Ordinal)));
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }

    [Theory]
    [InlineData("1/2 kg Hackfleisch", 500)]
    [InlineData("½ kg Hackfleisch", 500)]
    [InlineData("1 1/2 kg Hackfleisch", 1500)]
    [InlineData("1½ kg Hackfleisch", 1500)]
    [InlineData("1.5 kg Hackfleisch", 1500)]
    [InlineData("6 Butter 250g", 1500)]
    [InlineData("2x Butter 250 g", 500)]
    [InlineData("2 x 250 g Butter", 500)]
    [InlineData("Butter 4x125g", 500)]
    [InlineData("Hackfleisch 20% Fett 500 g", 500)]
    [InlineData("500 g Hackfleisch", 500)]
    [InlineData("1,5 kg Hackfleisch", 1500)]
    [InlineData("1,500 kg Hackfleisch", 1500)]
    [InlineData("1.500 g Hackfleisch", 1500)]
    [InlineData("Hackfleisch 1.200g", 1200)]
    [InlineData("1,250 Gramm Hackfleisch", 1250)]
    [InlineData("0,500 g Hackfleisch", null)]
    [InlineData("500 Gramm Hackfleisch", 500)]
    [InlineData("1 Kilo Hackfleisch", 1000)]
    [InlineData("1 Pfund Hackfleisch", 500)]
    [InlineData("1,5 Pfund Hackfleisch", 750)]
    [InlineData("1/2 Pfund Butter", 250)]
    [InlineData("Hackfleisch 1/2 kg", 500)]
    [InlineData("Hackfleisch 1 1/2 kg", 1500)]
    [InlineData("3 Hackfleisch 1/2 kg", null)]
    [InlineData("Butter 250g 2 Stück", null)]
    [InlineData("1/2 Huhn", null)]
    [InlineData("2 Hähnchen", null)]
    [InlineData("500 g Hack oder 400 g Wurst", null)]
    public void TheSizeOfATypedLine_IsCertain_OrUnknown(string name, int? grams)
    {
        var size = LineSize.Of(name);

        Assert.Equal(grams, (int?)size?.Amount);
        Assert.True(size is null or { Unit: PackSize.Grams });
    }

    [Fact]
    public void LitresInWords_AreLitres() =>
        Assert.Equal(new PackSize(2000, PackSize.Millilitres), LineSize.Of("2 Liter Rahm"));

    [Fact]
    public void ATickedLine_CrossesTheBorder_FromWhereItWasTicked()
    {
        var meat = Line("Hackfleisch", 1500, "g") with { Done = true, BoughtAt = "de", DoneAt = Now };

        Assert.Equal(1.5m, Use(BorderCount.Of([meat], [Swiss, German], [German, Swiss], "CH", Party(), NoPrices, Today), "meat").Amount);
        Assert.Equal(0m, Use(Count([meat with { BoughtAt = "ch" }]), "meat").Amount);
        Assert.Null(BorderCount.Of([meat], [], [German, Swiss], "CH", Party(), NoPrices, Today));
    }

    [Fact]
    public void TheMarketOfATick_StaysWhenTheTripMovesOn()
    {
        var list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _ = list.AddOwn("Hackfleisch");
        list.ChooseTrip("de");
        list.Toggle(ShoppingList.KeyOf("Hackfleisch"));
        list.ChooseTrip("ch");

        Assert.Equal("de", Assert.Single(list.GetAll()).BoughtAt);
        list.Toggle(ShoppingList.KeyOf("Hackfleisch"));
        Assert.Null(Assert.Single(list.GetAll()).BoughtAt);
    }

    [Fact]
    public void APointInMillilitres_IsAThousand() => Assert.Equal(new PackSize(1000, PackSize.Millilitres), LineSize.Of("1.000 ml Rahm"));

    [Fact]
    public void WhatWasTickedEarlier_CountsOnTheSameDay_ButIsNoNewsAtHome()
    {
        var clock = new TestClock { Now = Now };
        var list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json")) { Clock = clock };
        _ = list.AddOwn("900 g Hackfleisch");
        list.ChooseTrip("de");
        list.Toggle(ShoppingList.KeyOf("900 g Hackfleisch"));
        Assert.Equal(0.9m, CountOf(list, German)!.Uses[0].Amount);

        clock.Now = Now.AddMinutes(5);
        list.ChooseTrip(null);
        list.ChooseTrip("ch");
        Assert.Null(CountOf(list, Swiss));

        list.ChooseTrip(null); // ended by mistake, or back over the border
        list.ChooseTrip("de");
        Assert.Equal(0.9m, CountOf(list, German)!.Uses[0].Amount);
        Assert.Equal(0, CountOf(list, German, Today.AddDays(1))!.Uses[0].Amount);
    }

    private static BorderCount? CountOf(ShoppingListStore list, Market at, DateOnly? day = null) =>
        BorderCount.Of(list.GetAll(), [at], [German, Swiss], "CH", Party(), NoPrices, day ?? Today, since: list.TripStartedAt());

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void TickingALineAgain_LeavesWhatAlreadyLiesInTheCart()
    {
        var list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _ = list.AddOwn("Hackfleisch");
        list.ChooseTrip("de");
        list.Toggle(ShoppingList.KeyOf("Hackfleisch"));
        list.ChooseTrip("ch");
        list.SetRecipe("r1", [Line("Hackfleisch", 500, "g") with { RecipeId = "r1" }]);
        list.Toggle(ShoppingList.KeyOf("Hackfleisch"));

        Assert.Equal(["ch", "de"], list.GetAll().Select(e => e.BoughtAt).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AMarketNameOnBothSides_GivesNoPrice()
    {
        var twin = Swiss with { Id = "twin", Name = German.Name };

        Assert.Null(BorderCount.Of([Line("Butter")], [German], [German, twin], "CH", Party(), Paid(1m, German), Today)!.Value);
    }

    [Fact]
    public void AtHome_OrWithoutAKnownHome_NothingIsShown()
    {
        ShoppingEntry[] list = [Line("Hackfleisch", 500, "g")];

        Assert.Null(Count(list, Swiss));
        Assert.Null(BorderCount.Of(list, [German], [German], null, Party(), NoPrices, Today));
        Assert.Null(BorderCount.Of(list, [], [German], "CH", Party(), NoPrices, Today));
    }

    [Fact]
    public void Amounts_AddUp_AgainstTheLimitOfEveryoneWhoComesAlong()
    {
        ShoppingEntry[] list =
        [
            Line("Rinderhackfleisch", 800, "g"), Line("1 kg Pouletbrust"), Line("Bratwurst", 4, null),
            Line("Schinken", 300, "g", market: "ch"), Line("Olivenöl", 1, "l") with { Done = true, BoughtAt = "de", DoneAt = Now },
        ];

        var meat = Use(Count(list), "meat");
        Assert.Equal((1.8m, 1m, 0.8m, 3, 1), (meat.Amount, meat.Limit, meat.Over, meat.Lines, meat.Unweighed));
        Assert.Equal(0m, Use(Count(list, party: Party(2)), "meat").Over);
        Assert.Equal((1m, "l"), (Use(Count(list), "oil").Amount, Use(Count(list), "oil").Unit));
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
        Assert.Equal((38m, 0, 50m), (value.Sum, value.Unpriced.Count, value.SlipOver));
        Assert.Equal((3m, 1), (Count(list, prices: Paid(35m, Swiss))!.Value!.Sum, Count(list, prices: Paid(35m, Swiss))!.Value!.Unpriced.Count));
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
        Assert.Equal((150m * people, people), (value.FreeAtHome, value.People));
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
    public void AReceipt_ReplacesTheEstimateOfItsShop_AndLeavesTheOtherItsOwnWay()
    {
        var other = German with { Id = "de2", Name = "Markt de2" };
        var prices = Paid(100m, German);
        prices["BUTTER"] = [new("BUTTER", "Butter", 40m, other.Name, Now)];
        var bought = Line("Olivenöl") with { Done = true, DoneAt = Now, BoughtAt = German.Id };
        BorderCount With(params ShoppingEntry[] entries)
        {
            return BorderCount.Of(
                entries, [other, German], [German, other, Swiss], "CH", Party(), prices, Today, receipts: [ExportSlip.Of(German, Today, 62m, "CH")!])!;
        }

        var count = With(bought, Line("Butter"));

        Assert.Equal((102m, null), (count.Value!.Sum, count.Value.SlipOver));
        Assert.Equal([("de2", 40m, false, false), ("de", 62m, true, true)], count.Shops.Select(s => (s.Id, s.Sum, s.Reached, s.Paid)));
        // Something forgotten is a receipt of its own.
        count = With(bought, Line("Olivenöl", market: "de"));
        Assert.Equal((162m, null), (count.Value!.Sum, count.Value.SlipOver));
        Assert.Equal((100m, false), (count.Sums["de"], count.Shops.Single(s => s.Id == "de").Paid));
    }

    [Fact]
    public void WhatIsTickedAfterAReceipt_StaysInTheSum_UntilTheNextOne()
    {
        var late = Line("Olivenöl") with { Done = true, DoneAt = Now.AddMinutes(10), BoughtAt = German.Id };
        var first = ExportSlip.Of(German, Today, 62m, "CH")! with { SavedAt = Now };
        BorderCount With(params ExportSlip[] receipts)
        {
            return BorderCount.Of([late], [German], [German, Swiss], "CH", Party(), Paid(100m, German), Today, receipts: receipts)!;
        }

        Assert.Equal(162m, With(first).Value!.Sum);
        Assert.Equal((100m, false), (With(first).Shops[0].Sum, With(first).Shops[0].Paid));
        Assert.Equal(150m, With(first, ExportSlip.Of(German, Today, 88m, "CH")! with { SavedAt = Now.AddMinutes(20) }).Value!.Sum);
    }

    [Fact]
    public void WhatWasPaid_IsShown_WhileWhatIsStillOpenThereHasNoPrice()
    {
        var count = BorderCount.Of(
            [Line("Olivenöl")], [German], [German, Swiss], "CH", Party(), new Dictionary<string, IReadOnlyList<PaidPrice>>(), Today, receipts: [ExportSlip.Of(German, Today, 20m, "CH")!])!;

        Assert.Equal((20m, true), (count.Shops[0].Sum, count.Shops[0].Paid));
        Assert.Null(count.Value!.SlipOver); // the next receipt is still to come
    }

    [Fact]
    public void AReceiptOfAShopThatIsNoFavouriteAnyMore_StillCounts()
    {
        var gone = German with { Id = "gone", Name = "Markt weg" };
        var count = BorderCount.Of(
            [Line("Olivenöl")], [German], [German, Swiss], "CH", Party(), Paid(100m, German), Today, receipts: [ExportSlip.Of(gone, Today, 30m, "CH")!])!;

        Assert.Equal((130m, null), (count.Value!.Sum, count.Value.SlipOver));
        Assert.Equal(("Markt weg", 30m, true), (count.Shops[^1].Name, count.Shops[^1].Sum, count.Shops[^1].Paid));
    }

    [Fact]
    public void ExactlyTheLimit_IsNotReached() =>
        Assert.Equal((false, true), (new BorderShop("de", "Markt", 50m, 50, false).Reached, new BorderShop("de", "Markt", 50.01m, 50, false).Reached));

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

        Assert.Equal(["a", "b", "c"], BorderParty.Of(BorderTrip.None, null, people, []).PersonIds);
        Assert.Equal((1, 1), (BorderParty.Of(BorderTrip.None, null, [], []).Count, BorderParty.Of(BorderTrip.None, null, [], []).Grown));
        Assert.Equal(["a", "b"], BorderParty.Of(chosen, split, people, []).PersonIds);
        CookingGroup[] groups = [new("g", "Zuhause", ["a", "c"], IsDefault: true)];
        Assert.Equal(["a", "c"], BorderParty.Of(BorderTrip.None, null, people, groups).PersonIds);
        var later = BorderParty.Of(chosen with { ChosenAt = Now.AddMinutes(1) }, split, people, []);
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
