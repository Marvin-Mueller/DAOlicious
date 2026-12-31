using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>Scan to tick off: the scanned product ticks its line and can be kept as our product.</summary>
public sealed class ProductTickTests : IDisposable
{
    private const string Barcode = "4006381333931";

    private readonly TestDataDir _dir = new("dao-tick-");
    private readonly ShoppingListStore _list;
    private readonly ShoppingProductStore _kept;
    private readonly MarketStore _markets;
    private readonly FakeProductQuery _products = new();
    private readonly ManualTimeProvider _time = new();
    private readonly MarketWalkOrderStore _walks;
    private readonly CheckedProductStore _checked;
    private readonly TripLearning _learning;

    public ProductTickTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName)) { Clock = _time };
        _kept = new ShoppingProductStore(new HouseholdFolder(_dir));
        _markets = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
        var folder = new HouseholdFolder(_dir);
        _walks = new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName));
        _checked = new CheckedProductStore(folder);
        _learning = new TripLearning(_list, _markets, _walks, _checked, new BoughtProductStore(folder, _kept), () => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime));
        _ = _list.AddOwn("Milch");
        _ = _list.AddOwn("Brot");
        _products.Add(new ProductReadModel(Barcode, "Valflora Vollmilch UHT", "Valflora", "1 l", ProductState.Ok,
            [new ProductLabelLine("Milch", "milch", false)], [], [], [], false, null, DateTimeOffset.UnixEpoch));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private string Tick(params (string Key, string Value)[] fields) =>
        ProductEndpoints.Tick(new FormCollection(fields.ToDictionary(f => f.Key, f => new StringValues(f.Value))), _products, _list, _kept, _markets, _time, _learning);

    private ShoppingLine LineOf(string name) => ShoppingList.Merge(_list.GetAll()).Single(l => l.Name == name);

    [Fact]
    public void Tick_TicksOnlyThatLine_AndReturnsToTheAnswer()
    {
        var next = Tick(("code", Barcode), ("key", "MILCH"));

        Assert.Equal($"/shopping?scan={Barcode}&ticked=MILCH", next);
        Assert.True(LineOf("Milch").Done);
        Assert.False(LineOf("Brot").Done);
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void Tick_Twice_StaysTicked()
    {
        _ = Tick(("code", Barcode), ("key", "MILCH"));
        _ = Tick(("code", Barcode), ("key", "MILCH"));

        Assert.True(LineOf("Milch").Done);
    }

    [Fact]
    public void Keep_StoresTheStoredProductsName_WithTheBarcode()
    {
        _ = Tick(("code", Barcode), ("key", "MILCH"), ("keep", "1"));

        var kept = ShoppingProductStore.For(_kept.All(), "Milch");
        Assert.Equal(("Valflora Vollmilch UHT", Barcode, null), (kept?.Product, kept?.Barcode, kept?.Market));
    }

    [Theory]
    [InlineData("4006381333932", "MILCH")]
    [InlineData(Barcode, "KAESE")]
    [InlineData("4000000000006", "MILCH")] // valid barcode, but not a stored product
    public void WrongCodeOrUnknownLine_ChangesNothing(string code, string key)
    {
        var next = Tick(("code", code), ("key", key), ("keep", "1"));

        Assert.Equal("/shopping", next);
        Assert.All(ShoppingList.Merge(_list.GetAll()), l => Assert.False(l.Done));
        Assert.Empty(_kept.All());
    }

    [Fact]
    public void SavingTheItemSheetUnchanged_KeepsTheScannedBarcode()
    {
        _ = Tick(("code", Barcode), ("key", "MILCH"), ("keep", "1"));

        _ = _kept.Set("Milch", "Valflora Vollmilch UHT", null, _time.GetUtcNow());
        Assert.Equal(Barcode, ShoppingProductStore.For(_kept.All(), "Milch")?.Barcode);

        _ = _kept.Set("Milch", "Coop Vollmilch", null, _time.GetUtcNow());
        Assert.Null(ShoppingProductStore.For(_kept.All(), "Milch")?.Barcode);
    }

    [Fact]
    public void ScanTicks_SettleTheMarket_CountAsATrip_AndAnEndedOneStaysEnded()
    {
        OwnBrandsOfOneMarket();

        _ = Tick(("code", Barcode), ("key", "MILCH"));
        Assert.Equal("a", _list.TripMarketId());
        Assert.Equal("a", _list.GetAll().Single(e => e.Name == "Milch").BoughtAt);
        Assert.Equal(1, _walks.TripDays().GetValueOrDefault("a"));

        _time.Advance(TimeSpan.FromMinutes(5));
        _list.ChooseTrip(null);
        _time.Advance(TimeSpan.FromMinutes(5));
        _ = Tick(("code", OtherBarcode), ("key", "BROT"));
        Assert.Null(_list.TripMarketId());
    }

    [Fact]
    public void Tick_LearnsOnTheSecondDay_AndTheThirdLeavesItLearned_UnlessKeptByHand()
    {
        for (var day = 0; day < 3; day++)
        {
            _ = Tick(("code", Barcode), ("key", "MILCH"));
            _list.SetDone([("MILCH", false)]);
            _time.Advance(TimeSpan.FromDays(1));
        }

        Assert.True(ShoppingProductStore.For(_kept.All(), "Milch")?.Learned);
        var offered = Assert.Single(ProductScanLines.Find(_list, _kept, _markets, "Valflora Vollmilch UHT", Barcode, null).Lines);
        Assert.Equal((Barcode, true), (offered.Barcode, offered.Learned));

        _ = Tick(("code", Barcode), ("key", "MILCH"), ("keep", "1"));
        Assert.False(ShoppingProductStore.For(_kept.All(), "Milch")?.Learned);
    }

    private const string OtherBarcode = "7610200337450";

    private void OwnBrandsOfOneMarket()
    {
        File.WriteAllText(_markets.MarketsPath, """{"markets":[{"id":"a","chain":"migros","name":"Migros","street":"","city":"","lat":47.0,"lon":8.0}]}""");
        _markets.ToggleFavourite("a");
        foreach (var (code, brand) in new[] { (Barcode, "M-Budget"), (OtherBarcode, "M-Classic") })
        {
            _products.Add(new ProductReadModel(code, brand, brand, "", ProductState.Ok, [], [], [], [], false, null, DateTimeOffset.UnixEpoch));
            _checked.Remember(code, _time.GetUtcNow());
        }
    }

    [Fact]
    public void Shorten_DoesNotSplitASurrogatePair()
    {
        var name = new string('a', ShoppingProductStore.MaxProductLength - 1) + "\U0001F95B";

        Assert.Equal(new string('a', ShoppingProductStore.MaxProductLength - 1), ShoppingProductStore.Shorten(name));
        Assert.Equal("Milch", ShoppingProductStore.Shorten("Milch"));
    }
}
