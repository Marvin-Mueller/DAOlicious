using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Tests;

/// <summary>Where a kind of food is mostly cheaper, from the household's own prices (docs/plans/shopping-abroad.md, 2-4).</summary>
public sealed class KindPricesTests
{
    private const string Vegetables = "produce";
    private static readonly Market Dear = new("a", "", "Dorfladen", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly Market Cheap = new("b", "", "Quartierladen", "8001 Zürich", "", 47.37, 8.54, null);
    private static readonly Market Third = new("c", "", "Hofladen", "8002 Zürich", "", 47.36, 8.54, null);
    private static readonly Market German = new("d", "", "Grenzladen", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly DateTimeOffset At = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MostItemsCheaper_NameTheShop_WithTheTypicalDifference()
    {
        var kind = Find(Dear, ("Karotten", 2m, 1.80m), ("Lauch", 2m, 1.60m), ("Äpfel", 4m, 4.20m));

        Assert.NotNull(kind);
        Assert.Equal((Cheap, Dear, 10), (kind.Shop, kind.Than, kind.Percent));
        Assert.Equal([("Lauch", 20), ("Karotten", 10), ("Äpfel", -5)], kind.Items);
    }

    [Fact]
    public void TooFewItems_HalfOfThem_OrNoise_SayNothing()
    {
        Assert.Null(Find(Dear, ("Karotten", 2m, 1m), ("Lauch", 2m, 1m)));
        Assert.Null(Find(Dear, ("Karotten", 2m, 1m), ("Lauch", 2m, 1m), ("Äpfel", 2m, 3m), ("Birnen", 2m, 3m)));
        Assert.Null(Find(Dear, ("Karotten", 2m, 1.95m), ("Lauch", 2m, 1.95m), ("Äpfel", 2m, 1.95m)));
    }

    [Fact]
    public void AtTheCheaperShop_NothingIsShown() =>
        Assert.Null(Find(Cheap, ("Karotten", 2m, 1m), ("Lauch", 2m, 1m), ("Äpfel", 2m, 1m)));

    [Fact]
    public void OldPricesAndItemsOfNoKind_DoNotCount()
    {
        (string, decimal, decimal)[] items = [("Karotten", 2m, 1m), ("Lauch", 2m, 1m), ("Äpfel", 2m, 1m)];

        Assert.Empty(KindPrices.For(Dear, [Dear, Cheap], Prices(items, At.AddDays(-200)), Final(), _ => Vegetables));
        Assert.Empty(KindPrices.For(Dear, [Dear, Cheap], Prices(items, At), Final(), _ => ShoppingDepartments.Other));
    }

    [Fact]
    public void WithoutAShopForTheTrip_TheOneNobodyUndercuts_LeadsByItsSmallestMargin()
    {
        string[] items = ["Karotten", "Lauch", "Äpfel"];
        var prices = items.ToDictionary(
            ShoppingPriceStore.Key, n => (IReadOnlyList<PaidPrice>)[Paid(n, 10m, Dear, At), Paid(n, 6m, Cheap, At), Paid(n, 8m, Third, At)]);

        var kind = KindPrices.For(null, [Dear, Third, Cheap], prices, Final(), _ => Vegetables)[Vegetables];

        Assert.Equal((Cheap, Third, 25), (kind.Shop, kind.Than, kind.Percent));
    }

    [Fact]
    public void ALineWithItsOwnTwoPrices_OrAUsualShop_NeedsNoHint()
    {
        var prices = Prices([("Karotten", 2m, 1m), ("Lauch", 2m, 1m), ("Äpfel", 2m, 1m)], At);
        var kind = KindPrices.For(Dear, [Dear, Cheap], prices, Final(), _ => Vegetables)[Vegetables];
        var usual = Line("Fenchel");

        Assert.False(Helps(Line("Lauch")));
        Assert.True(Helps(Line("Lauch"), Line("Fenchel")));
        Assert.False(Helps(Line("Fenchel") with { Done = true }));
        Assert.False(KindPrices.Helps(kind, [usual], prices, new Dictionary<string, ItemProduct> { [usual.Key] = new(usual.Key, "Fenchel lose", Dear.Name, At) }, Final()));

        bool Helps(params ShoppingLine[] lines)
        {
            return KindPrices.Helps(kind, lines, prices, new Dictionary<string, ItemProduct>(), Final());
        }
    }

    [Fact]
    public void MeatAbroad_OnlyWhileItIsDutyFree()
    {
        var kind = new KindPrice(German, Dear, 40, []);

        Assert.True(Helps("800 g"));
        Assert.False(Helps("1500 g")); // one person brings a kilo

        bool Helps(string quantity)
        {
            return KindPrices.Helps(
                kind, [Line("Rindfleisch", quantity, ShoppingDepartments.MeatAndFish)], new Dictionary<string, IReadOnlyList<PaidPrice>>(),
                new Dictionary<string, ItemProduct>(), new FinalPrices(MarketCountry.Switzerland, [Dear, German], null, new BorderParty([], 1, 1), Today));
        }
    }

    private static KindPrice? Find(Market here, params (string Name, decimal Dear, decimal Cheap)[] items) =>
        KindPrices.For(here, [Dear, Cheap], Prices(items, At), Final(), _ => Vegetables).GetValueOrDefault(Vegetables);

    private static FinalPrices Final() => new(null, [Dear, Cheap, Third], null, new BorderParty([], 1, 1), Today);

    private static Dictionary<string, IReadOnlyList<PaidPrice>> Prices((string Name, decimal Dear, decimal Cheap)[] items, DateTimeOffset at) =>
        items.ToDictionary(i => ShoppingPriceStore.Key(i.Name), i => (IReadOnlyList<PaidPrice>)[Paid(i.Name, i.Dear, Dear, at), Paid(i.Name, i.Cheap, Cheap, at)]);

    private static PaidPrice Paid(string name, decimal amount, Market shop, DateTimeOffset at) =>
        new(ShoppingPriceStore.Key(name), name, amount, shop.Name, at);

    private static ShoppingLine Line(string name, string quantity = "", string department = Vegetables) =>
        new(ShoppingList.KeyOf(name), name, quantity, [], [], false, [], false, Department: department);
}
