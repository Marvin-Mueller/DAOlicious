using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The market from own brands and habit, and the product that is bought again (docs/features/learned-market.md).</summary>
public sealed class LearnedMarketTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private const string MigrosMilk = "4006381333931";
    private const string MigrosPasta = "7610200337450";
    private const string CoopRice = "7613269372691";

    private readonly TestDataDir _dir = new("dao-learned-");
    private readonly ShoppingListStore _list;
    private readonly MarketStore _markets;
    private readonly MarketWalkOrderStore _walks;
    private readonly CheckedProductStore _checked;
    private readonly ShoppingProductStore _kept;
    private readonly BoughtProductStore _bought;
    private readonly FakeProductQuery _products = new();
    private readonly TripLearning _learning;

    public LearnedMarketTests()
    {
        _ = Directory.CreateDirectory(_dir);
        var folder = new HouseholdFolder(_dir);
        var clock = new ManualTimeProvider();
        clock.Advance(Now - clock.GetUtcNow());
        _list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName)) { Clock = clock };
        _markets = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, MarketStore.FavouritesFileName));
        _walks = new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName));
        _checked = new CheckedProductStore(folder);
        _kept = new ShoppingProductStore(folder) { Removed = product => _bought!.Stop(product) };
        _bought = new BoughtProductStore(folder, _kept);
        _learning = new TripLearning(_list, _markets, _walks, _checked, _bought, static () => Monday);
        Product(MigrosMilk, "M-Budget");
        Product(MigrosPasta, "M-Classic, Migros");
        Product(CoopRice, "Prix Garantie");
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private void Product(string code, string brand) =>
        _products.Add(new ProductReadModel(code, brand, brand, "", ProductState.Ok, [], [], [], [], false, null, DateTimeOffset.UnixEpoch));

    private void Favourites(params (string Id, string Chain)[] markets)
    {
        File.WriteAllText(_markets.MarketsPath, System.Text.Json.JsonSerializer.Serialize(new
        {
            markets = markets.Select(m => new { id = m.Id, chain = m.Chain, name = m.Id, street = "", city = "", lat = 47.0, lon = 8.0 }),
        }));
        foreach (var (id, _) in markets)
        {
            _markets.ToggleFavourite(id);
        }

        Assert.Equal(markets.Length, _markets.Favourites().Count);
    }

    private void Scan(params string[] codes)
    {
        foreach (var code in codes)
        {
            _checked.Remember(code, Now.AddMinutes(-5));
        }
    }

    private void Trips(string market, int days, DateTimeOffset last) =>
        _walks.Record(Enumerable.Range(0, days).Select(d => new WalkTick(market, "MILCH", "dairy", last.AddDays(-d))));

    [Theory]
    [InlineData("M-Budget", "migros")]
    [InlineData("m-classic", "migros")]
    [InlineData("Anna\u2019s Best", "migros")]
    [InlineData("Coop Free From", "coop")]
    [InlineData("Coop, Naturaplan", "coop")]
    [InlineData("Milbona", "lidl")]
    [InlineData("Coopers", null)]
    [InlineData("Farmer's Snack", null)]
    [InlineData("Barilla", null)]
    [InlineData("M-Budget, Milbona", null)]
    [InlineData(null, null)]
    public void ChainOf_KnowsOwnBrandsOnly(string? brands, string? chain) => Assert.Equal(chain, OwnBrands.ChainOf(brands));

    [Fact]
    public void TwoOwnBrandsOfOneChain_SetTheMarket()
    {
        Favourites(("a", "migros"), ("b", "coop"));
        Scan(MigrosMilk);
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());

        Scan(MigrosPasta);
        _learning.SettleMarket(_products, Now);
        Assert.Equal("a", _list.TripMarketId());
    }

    [Fact]
    public void TwoChainsSideBySide_OrOldScans_SettleNothing()
    {
        Favourites(("a", "migros"), ("b", "coop"));
        Scan(MigrosMilk, MigrosPasta);
        _learning.SettleMarket(_products, Now + TripLearning.SameTrip);
        Assert.Null(_list.TripMarketId());

        Scan(CoopRice);
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());
    }

    [Fact]
    public void AChosenMarketStays_AndOneEndedByHandDoesNotReturn()
    {
        Favourites(("a", "migros"), ("b", "coop"));
        Scan(MigrosMilk, MigrosPasta);
        _list.ChooseTrip("b");
        _learning.SettleMarket(_products, Now);
        Assert.Equal("b", _list.TripMarketId());

        _list.ChooseTrip("a");
        _list.ChooseTrip(null);
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());

        // Counted from the ending, not from the last tick; later it is a new trip.
        Scan(MigrosMilk, MigrosPasta);
        _learning.SettleMarket(_products, Now + TripLearning.SameTrip - TimeSpan.FromMinutes(10));
        Assert.Null(_list.TripMarketId());
        _checked.Remember(MigrosMilk, Now + TripLearning.EndedByHand);
        _checked.Remember(MigrosPasta, Now + TripLearning.EndedByHand);
        _learning.SettleMarket(_products, Now + TripLearning.EndedByHand);
        Assert.Equal("a", _list.TripMarketId());
    }

    [Fact]
    public void AMarketEndedByClearingTheList_OrByItsLastStop_DoesNotReturn()
    {
        Favourites(("a", "migros"));
        Scan(MigrosMilk, MigrosPasta);
        _list.ChooseTrip("a");
        _list.Clear();
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());

        _list.ChooseTrip("a");
        Assert.Null(_list.EndedTrip());
        _list.RemoveTripStop("a");
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());
    }

    [Fact]
    public void SeveralMarketsOfTheChain_TakeTheUsualOne()
    {
        Favourites(("a", "migros"), ("c", "migros"));
        Scan(MigrosMilk, MigrosPasta);
        _learning.SettleMarket(_products, Now);
        Assert.Null(_list.TripMarketId());

        Trips("c", MarketTrip.UsualTrips, Now.AddDays(-1));
        _learning.SettleMarket(_products, Now);
        Assert.Equal("c", _list.TripMarketId());
    }

    private static Market M(string id, int distance) => new(id, "migros", id, "", "", 47.0, 8.0, distance);

    [Fact]
    public void Order_UsualMarketsLead_MostTripsFirst()
    {
        var trips = new Dictionary<string, int> { ["rare"] = MarketTrip.UsualTrips - 1, ["usual"] = 3, ["most"] = 7 };

        var order = MarketTrip.Order([M("near", 10), M("rare", 20), M("usual", 30), M("most", 40)], Now.DateTime, "near", trips);

        Assert.Equal(["most", "usual", "near", "rare"], order.Select(m => m.Id));
    }

    [Fact]
    public void BoughtOnTwoDays_BecomesOurProduct_OnceOnly()
    {
        Assert.False(_bought.Note("Milch", "Vollmilch", "Migros City", Monday, Now, MigrosMilk));
        Assert.False(_bought.Note("Milch", "Vollmilch", "Migros City", Monday, Now, MigrosMilk));
        Assert.Empty(_kept.All());

        Assert.True(_bought.Note("Milch", "Vollmilch", "Migros City", Monday.AddDays(7), Now, MigrosMilk));
        var kept = ShoppingProductStore.For(_kept.All(), "Milch");
        Assert.Equal(("Vollmilch", MigrosMilk, true), (kept?.Product, kept?.Barcode, kept?.Learned));
    }

    [Fact]
    public void AnotherProductInBetween_LearnsNothing()
    {
        _ = _bought.Note("Milch", "Vollmilch", null, Monday, Now);
        _ = _bought.Note("Milch", "Hafermilch", null, Monday.AddDays(1), Now);
        Assert.False(_bought.Note("Milch", "Vollmilch", null, Monday.AddDays(2), Now));
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void AProductSetByHand_Wins_AlsoAtAnotherMarket()
    {
        _ = _kept.Set("Milch", "Handverlesen", "Coop", Now.AddDays(-30));
        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday, Now);
        Assert.False(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now));

        _ = _bought.Note("Milch", "Vollmilch", "Migros", Monday, Now);
        Assert.True(_bought.Note("Milch", "Vollmilch", "Migros", Monday.AddDays(1), Now));
        Assert.Equal("Handverlesen", ShoppingProductStore.For(_kept.All(), "Milch")?.Product);
    }

    [Fact]
    public void ATakenAwayProduct_DoesNotComeBack()
    {
        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday, Now);
        Assert.True(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now));

        Assert.True(_kept.Set("Milch", "", "Coop", Now));
        Assert.False(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(2), Now));
        Assert.False(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(3), Now));
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void AProductSetByHandAndTakenAway_IsNotLearned()
    {
        _ = _kept.Set("Milch", "Handverlesen", "Coop", Now);
        Assert.True(_kept.Set("Milch", "", "Coop", Now));

        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday, Now);
        Assert.False(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now));
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void AProductTakenAwayWithoutAMarket_StaysAwayAtEveryOne()
    {
        _ = _kept.Set("Milch", "Vollmilch", null, Now);
        Assert.True(_kept.Set("Milch", "", null, Now));

        foreach (var market in new[] { "Coop", null })
        {
            _ = _bought.Note("Milch", "Vollmilch", market, Monday, Now);
            Assert.False(_bought.Note("Milch", "Vollmilch", market, Monday.AddDays(1), Now));
        }

        Assert.Empty(_kept.All());

        // Only that item: another one is learned as usual.
        _ = _bought.Note("Brot", "Zopf", "Coop", Monday, Now);
        Assert.True(_bought.Note("Brot", "Zopf", "Coop", Monday.AddDays(1), Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AProductTakenAwayAtOneMarket_IsNotLearnedWithoutAMarket_ButAtAnother(string? none)
    {
        _ = _kept.Set("Milch", "Vollmilch", "Coop", Now);
        Assert.True(_kept.Set("Milch", "", "Coop", Now));

        _ = _bought.Note("Milch", "Vollmilch", none, Monday, Now);
        Assert.False(_bought.Note("Milch", "Vollmilch", none, Monday.AddDays(1), Now));
        Assert.Empty(_kept.All("Coop"));

        _ = _bought.Note("Milch", "Vollmilch", "Migros", Monday, Now);
        Assert.True(_bought.Note("Milch", "Vollmilch", "Migros", Monday.AddDays(1), Now));
        Assert.Equal("Migros", Assert.Single(_kept.All().Values).Market);
    }

    [Fact]
    public void AStop_OutlivesTheLimit()
    {
        _ = _kept.Set("Milch", "Vollmilch", "Coop", Now.AddYears(-1));
        _ = _kept.Set("Milch", "", "Coop", Now);
        var file = Path.Combine(_dir, BoughtProductStore.FileName);
        var stopped = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsArray();
        foreach (var i in Enumerable.Range(0, BoughtProductStore.MaxItems))
        {
            stopped.Add(System.Text.Json.Nodes.JsonNode.Parse($$"""{"item":"I{{i}}","product":"P","market":null,"day":"2026-12-06"}"""));
        }

        File.WriteAllText(file, stopped.ToJsonString());
        var bought = new BoughtProductStore(new HouseholdFolder(_dir), _kept);
        _ = bought.Note("Brot", "Zopf", null, Monday, Now);
        _ = bought.Note("Milch", "Vollmilch", "Coop", Monday, Now);
        Assert.False(bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now));
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void ALearnedProduct_SavedUnchanged_StaysLearned_MovedOrChangedItIsByHand()
    {
        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday, Now, MigrosMilk);
        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now, MigrosMilk);
        _ = _kept.Set("Milch", "Vollmilch", "Coop", Now);
        var learned = Assert.Single(_kept.All().Values);
        Assert.True(learned.Learned);

        _kept.Move(learned, "Milch", "Migros", Now);
        var moved = Assert.Single(_kept.All().Values);
        Assert.Equal(("Migros", false), (moved.Market, moved.Learned));

        // The old market is not stopped by the move.
        _ = _bought.Note("Milch", "Bergmilch", "Coop", Monday.AddDays(2), Now);
        Assert.True(_bought.Note("Milch", "Bergmilch", "Coop", Monday.AddDays(3), Now));
        _ = _kept.Set("Milch", "Heumilch", "Coop", Now);
        Assert.False(ShoppingProductStore.For(_kept.All("Coop"), "Milch")?.Learned);
    }

    [Fact]
    public void AReceiptOfTheSameDay_KeepsTheScan_AndOneConfirmedByHandReplacesALearnedOne()
    {
        _ = _bought.Note("Milch", "Vollmilch", "Coop", Monday, Now, MigrosMilk);
        _ = _bought.Note("Milch", "VOLLM UHT", "Coop", Monday, Now);
        Assert.True(_bought.Note("Milch", "Vollmilch", "Coop", Monday.AddDays(1), Now, MigrosMilk));

        Assert.True(_kept.Learn("Milch", "VOLLM UHT", "Coop", Now));
        Assert.False(ShoppingProductStore.For(_kept.All(), "Milch")?.Learned);
    }
}
