using DAOlicious.Data;
using DAOlicious.Domain;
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
    private readonly TimeProvider _time = TimeProvider.System;
    private readonly TripLearning _learning;

    public ProductTickTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        _kept = new ShoppingProductStore(new HouseholdFolder(_dir));
        _markets = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
        var folder = new HouseholdFolder(_dir);
        _learning = new TripLearning(_list, _markets, new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName)),
            new CheckedProductStore(folder), new BoughtProductStore(folder, _kept), static () => new DateOnly(2026, 12, 7));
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
    public void Shorten_DoesNotSplitASurrogatePair()
    {
        var name = new string('a', ShoppingProductStore.MaxProductLength - 1) + "\U0001F95B";

        Assert.Equal(new string('a', ShoppingProductStore.MaxProductLength - 1), ShoppingProductStore.Shorten(name));
        Assert.Equal("Milch", ShoppingProductStore.Shorten("Milch"));
    }
}
