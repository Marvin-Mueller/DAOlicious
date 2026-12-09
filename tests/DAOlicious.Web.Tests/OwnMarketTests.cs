using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Own shops the household adds by hand (wish 48f).</summary>
public sealed class OwnMarketTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-own-market-" + Guid.NewGuid().ToString("N"));
    private readonly MarketStore _store;

    public OwnMarketTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _store = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Create_TrimsAndCuts_KeepsPlaceAndKind()
    {
        var market = OwnMarket.Create("  Asia-Laden \r\n am  Bahnhof ", " Bahnhofplatz 3 ", MarketKinds.Organic, 47.3781234, 8.5401234);

        Assert.NotNull(market);
        Assert.StartsWith(OwnMarket.IdPrefix, market.Id, StringComparison.Ordinal);
        Assert.Equal(OwnMarket.Chain, market.Chain);
        Assert.Equal("Asia-Laden am Bahnhof", market.Name);
        Assert.Equal("Bahnhofplatz 3", market.Address);
        Assert.Equal(MarketKinds.Organic, MarketKinds.Of(market));
        Assert.Equal((47.37812, 8.54012), (market.Lat, market.Lon));
        Assert.True(OwnMarket.IsOwn(market));
        Assert.True(OwnMarket.HasPlace(market));
        Assert.Null(market.DistanceM);
        Assert.Empty(market.Hints ?? []);

        var longName = OwnMarket.Create(new string('a', 200), new string('b', 300), null, null, null)!;
        Assert.Equal(OwnMarket.MaxName, longName.Name.Length);
        Assert.Equal(OwnMarket.MaxAddress, longName.Address.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t ")]
    public void Create_WithoutName_IsNull(string? name) =>
        Assert.Null(OwnMarket.Create(name, "Bahnhofplatz 3", MarketKinds.Supermarket, 47.4, 8.5));

    [Theory]
    [InlineData(null, 8.5)]
    [InlineData(47.4, null)]
    [InlineData(95.0, 8.5)]
    [InlineData(47.4, 190.0)]
    [InlineData(double.NaN, 8.5)]
    [InlineData(0.0, 0.0)]
    public void Create_WithoutValidPlace_HasNoPlace(double? lat, double? lon)
    {
        var market = OwnMarket.Create("Hofladen", "", "unknown-kind", lat, lon)!;

        Assert.False(OwnMarket.HasPlace(market));
        Assert.Equal(MarketKinds.Supermarket, market.Kind);
    }

    [Fact]
    public void Create_GivesEachShopItsOwnId() =>
        Assert.NotEqual(OwnMarket.Create("A", "", null, null, null)!.Id, OwnMarket.Create("A", "", null, null, null)!.Id);

    [Fact]
    public void ChainMarkets_AreNotOwn() =>
        Assert.False(OwnMarket.IsOwn(new Market("node/1", "migros", "Migros", "", "", 47.4, 8.5, 100)));

    [Fact]
    public void AddOwn_IsAFavourite_AndTakingItOffDeletesIt()
    {
        var market = OwnMarket.Create("Hofladen", "Feldweg 1", MarketKinds.Organic, null, null)!;

        Assert.True(_store.AddOwn(market));
        var stored = Assert.Single(_store.Favourites());
        Assert.Equal((market.Id, market.Name, market.Address, market.Kind), (stored.Id, stored.Name, stored.Address, stored.Kind));
        Assert.Contains(market.Id, _store.FavouriteIds());

        _store.ToggleFavourite(market.Id);
        Assert.Empty(_store.Favourites());
        // Gone for good: it is in no loaded list to mark again.
        _store.ToggleFavourite(market.Id);
        Assert.Empty(_store.Favourites());
    }

    [Fact]
    public void AddOwn_RefusesChainMarkets_AndStopsAtTheCap()
    {
        Assert.False(_store.AddOwn(new Market("node/1", "migros", "Migros", "", "", 47.4, 8.5, null)));

        for (var i = 0; i < OwnMarket.MaxPerHousehold; i++)
        {
            Assert.True(_store.AddOwn(OwnMarket.Create($"Laden {i}", "", null, null, null)!));
        }

        Assert.False(_store.AddOwn(OwnMarket.Create("Noch einer", "", null, null, null)!));
        Assert.Equal(OwnMarket.MaxPerHousehold, _store.Favourites().Count);
    }
}
