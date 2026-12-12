namespace DAOlicious.Web.Tests;

/// <summary>The trip choice on the shopping page itself (markets from <see cref="MarketStoreTests.SampleJson"/>).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task EmptyShoppingList_ChosenMarket_StaysVisibleWithAWayBack()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        Assert.Equal("node/1", _list.TripMarketId());

        var html = await PageAsync("/shopping");
        Assert.Contains("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
        Assert.Contains("Nicht mehr hier", html, StringComparison.Ordinal);
        Assert.Contains("Coop City", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        Assert.Null(_list.TripMarketId());
        html = await PageAsync("/shopping");
        Assert.DoesNotContain("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutFavourites_TheChosenChainSuggestsMarkets_AndATripMakesItAFavourite()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        var before = await PageAsync("/shopping");
        Assert.DoesNotContain("Aus deinen Ketten", before, StringComparison.Ordinal);

        _ = await PostAsync("/shopping/markets/chains", new() { ["kette"] = "migros" });
        var html = await PageAsync("/shopping");

        Assert.Contains("Aus deinen Ketten in der Nähe", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Coop City", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });

        Assert.Equal("node/1", _list.TripMarketId());
        Assert.Contains("node/1", _markets.FavouriteIds());
        html = await PageAsync("/shopping");
        Assert.Contains("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Aus deinen Ketten", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Trip_ForAMarketThatWasNeverLoaded_ChangesNothing()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/999" });

        Assert.Null(_list.TripMarketId());
        Assert.Empty(_markets.FavouriteIds());
    }
}
