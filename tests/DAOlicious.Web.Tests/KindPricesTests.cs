using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;

namespace DAOlicious.Web.Tests;

/// <summary>Where a kind of food is mostly cheaper, from the household's own prices (docs/features/shopping-abroad.md, 2-4).</summary>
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

        Assert.Empty(KindPrices.Compare([Dear, Cheap], Prices(items, At.AddDays(-200)), Final(), _ => Vegetables)[Vegetables]);
        Assert.Empty(KindPrices.Compare([Dear, Cheap], Prices(items, At), Final(), _ => ShoppingDepartments.Other));
    }

    [Fact]
    public void WithoutAShopForTheTrip_TheOneNobodyUndercuts_LeadsByItsSmallestMargin()
    {
        string[] items = ["Karotten", "Lauch", "Äpfel"];
        var prices = items.ToDictionary(
            ShoppingPriceStore.Key, n => (IReadOnlyList<PaidPrice>)[Paid(n, 10m, Dear, At), Paid(n, 6m, Cheap, At), Paid(n, 8m, Third, At)]);
        var pairs = KindPrices.Compare([Dear, Third, Cheap], prices, Final(), _ => Vegetables)[Vegetables];

        var kind = KindPrices.Best(pairs, null, [Line("Fenchel")], prices, _ => null, Final());

        Assert.NotNull(kind);
        Assert.Equal((Cheap, Third, 25), (kind.Shop, kind.Than, kind.Percent));
    }

    [Fact]
    public void ALineWithItsOwnTwoPrices_OrAUsualShop_NeedsNoHint()
    {
        var prices = Prices([("Karotten", 2m, 1m), ("Lauch", 2m, 1m), ("Äpfel", 2m, 1m)], At);
        var old = Prices([("Spinat", 2m, 1m)], At.AddDays(-250));
        var pairs = KindPrices.Compare([Dear, Cheap], prices, Final(), _ => Vegetables)[Vegetables];

        Assert.Null(Hint(null, Line("Lauch")));
        Assert.NotNull(Hint(null, Line("Lauch"), Line("Fenchel")));
        Assert.NotNull(Hint(null, Line("Spinat"))); // both prices are too old for an arrow
        Assert.Null(Hint(null, Line("Fenchel") with { Done = true }));
        Assert.Null(Hint(Dear.Id, Line("Fenchel")));

        KindPrice? Hint(string? usual, params ShoppingLine[] lines)
        {
            return KindPrices.Best(pairs, Dear, lines, prices.Concat(old).ToDictionary(), _ => usual, Final());
        }
    }

    [Fact]
    public void WithoutRoomForMeatAbroad_TheNextCheaperShopAtHomeIsNamed()
    {
        KindPrice[] pairs = [new(German, Dear, 40, []), new(Cheap, Dear, 10, [])];

        Assert.Equal(German, Hint("800 g", []));
        Assert.Equal(Cheap, Hint("1500 g", [])); // one person brings a kilo
        Assert.Equal(German, Hint("800 g", ["800 g Rindfleisch"])); // planned abroad, so its own weight is used already
        Assert.Equal(Cheap, Hint("800 g", ["800 g Rindfleisch", "800 g Hackfleisch"]));

        Market? Hint(string quantity, string[] planned)
        {
            var count = BorderCount.Of(
                [.. planned.Select((name, i) => new ShoppingEntry($"{i}", name[6..], 800, "g", null, [], false, null, null, false, Department: ShoppingDepartments.MeatAndFish, MarketId: German.Id))],
                [German], [Dear, German], MarketCountry.Switzerland, new BorderParty([], 1, 1), new Dictionary<string, IReadOnlyList<PaidPrice>>(), Today);
            var final = new FinalPrices(MarketCountry.Switzerland, [Dear, German, Cheap], count, new BorderParty([], 1, 1), Today);
            return KindPrices.Best(pairs, Dear, [Line("Rindfleisch", quantity, ShoppingDepartments.MeatAndFish)], new Dictionary<string, IReadOnlyList<PaidPrice>>(), _ => null, final)?.Shop;
        }
    }

    private static KindPrice? Find(Market here, params (string Name, decimal Dear, decimal Cheap)[] items)
    {
        var prices = Prices(items, At);
        var pairs = KindPrices.Compare([Dear, Cheap], prices, Final(), _ => Vegetables)[Vegetables];
        return KindPrices.Best(pairs, here, [Line("Fenchel")], prices, _ => null, Final());
    }

    private static FinalPrices Final() => new(null, [Dear, Cheap, Third], null, new BorderParty([], 1, 1), Today);

    private static Dictionary<string, IReadOnlyList<PaidPrice>> Prices((string Name, decimal Dear, decimal Cheap)[] items, DateTimeOffset at) =>
        items.ToDictionary(i => ShoppingPriceStore.Key(i.Name), i => (IReadOnlyList<PaidPrice>)[Paid(i.Name, i.Dear, Dear, at), Paid(i.Name, i.Cheap, Cheap, at)]);

    private static PaidPrice Paid(string name, decimal amount, Market shop, DateTimeOffset at) =>
        new(ShoppingPriceStore.Key(name), name, amount, shop.Name, at);

    private static ShoppingLine Line(string name, string quantity = "", string department = Vegetables) =>
        new(ShoppingList.KeyOf(name), name, quantity, [], [], false, [], false, Department: department);
}
