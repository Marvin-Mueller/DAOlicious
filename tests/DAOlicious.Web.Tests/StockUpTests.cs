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
    public void ALine_IsSuggestedUnlessItHasAnAmount_AnotherShop_OrIsTicked()
    {
        _ = Assert.Single(For("Reis", 2m, 4m, Kilo, open: [Line("")]));
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("500 g")]));
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("") with { Done = true }])); // in the trolley already
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("") with { MarketId = Swiss.Id }]));
    }

    [Fact]
    public void PacksInPieces_CountInTheSum_ButNotAgainstAnAllowance()
    {
        var two = new PackSize(2, PackSize.Pieces);
        Assert.Empty(For("Rindssteak", 5m, 10m, two));
        Assert.Equal(6, Assert.Single(For("Kakao", 5m, 10m, two)).Packs);
        // Alone, 150 francs are about 173 euros: four packs of 40 fit, a fifth does not.
        Assert.Equal(4, Assert.Single(For("Kakao", 40m, 80m, two)).Packs);
    }

    [Fact]
    public void AHomePriceWithoutAPack_ComparesWithNothing() =>
        Assert.Empty(For("Reis", 2m, 9m, Kilo, homePack: new PackSize(1, PackSize.Pieces)));

    [Fact]
    public void ALineARecipeNeeds_StaysAsItIs() =>
        Assert.Empty(For("Reis", 2m, 4m, Kilo, open: [Line("") with { Recipes = ["Demo"] }]));

    [Theory]
    [InlineData("Basmatireis", "rice-pasta")]
    [InlineData("Weissmehl", "flour-oats")]
    [InlineData("Rindshackfleisch", "mince")]
    [InlineData("Pouletbrust", "poultry")]
    [InlineData("Rindsfilet", "meat")]
    [InlineData("Schweinebraten", "meat")]
    [InlineData("Kalbsschnitzel", "meat")]
    [InlineData("Rumpsteak", "meat")]
    [InlineData("Entrecôte", "meat")]
    [InlineData("Lammkotelett", "meat")]
    [InlineData("Rinderhüftsteak", "meat")]
    [InlineData("Poulet", "poultry")]
    [InlineData("Eglifilet", null)]
    [InlineData("Felchenfilet", null)]
    [InlineData("Matjesfilet", null)]
    [InlineData("Thonfilet", null)]
    [InlineData("Thunfilet", null)]
    [InlineData("Thonsteak", null)]
    [InlineData("Tuna Steak", null)]
    [InlineData("Tilapiafilet", null)]
    [InlineData("Doradenfilet", null)]
    [InlineData("Saiblingsfilet", null)]
    [InlineData("Heilbuttfilet", null)]
    [InlineData("Seezungenfilet", null)]
    [InlineData("Filet (Egli)", null)]
    [InlineData("Filet", null)]
    [InlineData("Steak", null)]
    [InlineData("Planted Steak", null)]
    [InlineData("Blumenkohlschnitzel", null)]
    [InlineData("Sauerbraten", null)]
    [InlineData("Hackbraten", null)]
    [InlineData("Rumpsteak mariniert", null)]
    [InlineData("Hähnchenschenkel mariniert", null)]
    [InlineData("Rindsfilet im Teig", null)]
    [InlineData("Pouletbouillon", null)]
    [InlineData("Poulet Fleischkäse", null)]
    [InlineData("Pouletflügeli gewürzt", null)]
    [InlineData("Poulet Cordon bleu", null)]
    [InlineData("Rindfleisch getrocknet", null)]
    [InlineData("Rindfleisch Bouillon", null)]
    [InlineData("Hundefutter Rindfleisch", null)]
    [InlineData("Milchreis", null)]
    [InlineData("Milchreis gekocht", null)]
    [InlineData("Veganes Hackfleisch", null)]
    [InlineData("Lachssteak", null)]
    [InlineData("Thunfischfilet", null)]
    [InlineData("Rohschinken", null)]
    [InlineData("Pouletwurst", null)]
    [InlineData("Zuckermais", null)]
    public void OnlyFoodsThatKeep_AreKnown(string name, string? key) => Assert.Equal(key, StockFoods.Default.Of(name)?.Key);

    [Theory]
    [InlineData("1.5 kg Hackfleisch", true)]
    [InlineData("Pouletbrust", true)]
    [InlineData("Pouletbrust mariniert", true)]
    [InlineData("Lammkeule", true)]
    [InlineData("Entenbrust", true)]
    [InlineData("Ente", true)]
    [InlineData("Kaninchen", true)]
    [InlineData("Hirschfilet", true)]
    [InlineData("Rehrücken", true)]
    [InlineData("Kalbsleber", true)]
    [InlineData("Steak", true)]
    [InlineData("Schnitzel", true)]
    [InlineData("Kotelett", true)]
    [InlineData("Rindsentrecôte", true)]
    [InlineData("Bratwurst", true)]
    [InlineData("Lachsfilet", true)]
    [InlineData("Wildlachsfilet", true)]
    [InlineData("Forelle", true)]
    [InlineData("Thunfischsteak", true)]
    [InlineData("Crevetten", true)]
    [InlineData("Muscheln", true)]
    [InlineData("Sardinen", true)]
    [InlineData("Tintenfisch", true)]
    [InlineData("Suppenhuhn", true)]
    [InlineData("Hackfleisch mit Suppengemüse", true)]
    [InlineData("Steak, gewürzt", true)]
    [InlineData("Kalbsnuss", true)]
    [InlineData("Mett", true)]
    [InlineData("Zwiebelmett", true)]
    [InlineData("Hackepeter", true)]
    [InlineData("Geflügelbrust", true)]
    [InlineData("Tafelspitz", true)]
    [InlineData("Rouladen", true)]
    [InlineData("Kalbshaxe", true)]
    [InlineData("Eisbein", true)]
    [InlineData("Carpaccio", true)]
    [InlineData("Sushi", true)]
    [InlineData("Sashimi", true)]
    [InlineData("Thunfischtatar", true)]
    [InlineData("Thunfisch frisch", true)]
    [InlineData("Goldbrasse", true)]
    [InlineData("Sepia", true)]
    [InlineData("Hühnereier", false)]
    [InlineData("Schweineschmalz", false)]
    [InlineData("Lachsöl", false)]
    [InlineData("Filetbohnen", false)]
    [InlineData("Wild Reis", false)]
    [InlineData("Sushireis", false)]
    [InlineData("Mettwurst", false)]
    [InlineData("Randencarpaccio", false)]
    [InlineData("Nussbraten", false)]
    [InlineData("Salami", false)]
    [InlineData("Schinken", false)]
    [InlineData("Lachsschinken", false)]
    [InlineData("Wienerwurst", false)]
    [InlineData("Räucherlachs", false)]
    [InlineData("Lachs, geräuchert", false)]
    [InlineData("Thunfisch", false)]
    [InlineData("Forelle in Öl", false)]
    [InlineData("Sardinen (Dose)", false)]
    [InlineData("TK Lachsfilet", false)]
    [InlineData("Poulet tiefgekühlt", false)]
    [InlineData("Fischstäbchen", false)]
    [InlineData("Fischsauce", false)]
    [InlineData("Haselnüsse", false)]
    [InlineData("Muschelnudeln", false)]
    [InlineData("Austernpilze", false)]
    [InlineData("Entsafter", false)]
    [InlineData("Rehydrierte Linsen", false)]
    [InlineData("Vegane Schnitzel", false)]
    [InlineData("Brot", false)]
    public void OnlyFreshMeatAndFish_AreToFreezeAtOnce(string name, bool fresh) =>
        Assert.Equal(fresh, StockFoods.Default.IsFreshMeatOrFish(name, department: null));

    [Theory]
    [InlineData("Thunfisch", "meat-fish", true)]
    [InlineData("Sonntagsstück", "meat-fish", true)]
    [InlineData("Kalbsnuss", "meat-fish", true)]
    [InlineData("Salami", "meat-fish", false)]
    [InlineData("Sardinen", "pantry", false)] // a tin from the shelf
    [InlineData("Lachsfilet", "frozen", false)]
    public void WhatToFreeze_FollowsTheDepartmentOfTheLine(string name, string department, bool fresh) =>
        Assert.Equal(fresh, StockFoods.Default.IsFreshMeatOrFish(name, department));

    private static (int, bool) Shape(StockSuggestion s) => (s.Packs, s.Freeze);

    private static PantryItem Row(params PantryAmount[] amounts) => new(ShoppingList.KeyOf("Reis"), "Reis", amounts, "pantry", Today);

    private static PaidPrice Paid(string name, decimal amount, Market market, PackSize? pack) =>
        new("X", name, amount, market.Name, At, pack, Currency.Franc) { Paid = new Money(amount, MarketCountry.Currency(market)!) };

    private static ShoppingLine Line(string quantity) =>
        new(ShoppingList.KeyOf("Reis"), "Reis", quantity, [], [], false, [], false, Department: "pantry");

    private static IReadOnlyList<StockSuggestion> For(
        string name, decimal there, decimal? here, PackSize? pack, int people = 1, IReadOnlyList<Market>? trip = null,
        IReadOnlyList<PantryItem>? pantry = null, IReadOnlyList<ShoppingLine>? open = null, PackSize? homePack = null)
    {
        int[] weeks = [-28, -21, -14, -7];
        var habits = weeks.Aggregate<int, IReadOnlyList<BuyingHabit>>(
            [], (all, d) => BuyingHabits.Buy(all, ShoppingList.KeyOf(name), name, "pantry", own: true, Today.AddDays(d)));
        PaidPrice[] paid = here is { } home ? [Paid(name, there, German, pack), Paid(name, home, Swiss, homePack ?? pack)] : [Paid(name, there, German, pack)];
        var prices = new Dictionary<string, IReadOnlyList<PaidPrice>> { [ShoppingPriceStore.Key(name)] = paid };
        var final = new FinalPrices(MarketCountry.Switzerland, [German, Swiss], null, new BorderParty([], people, people), Today);
        return StockUp.For(habits, open ?? [], pantry ?? [], trip ?? [German], prices, final, StockFoods.Default, Today);
    }
}
