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

        var html = await PageAsync("/einkauf");
        Assert.Contains("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
        Assert.Contains("Nicht mehr hier", html, StringComparison.Ordinal);
        Assert.Contains("Coop City", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        Assert.Null(_list.TripMarketId());
        html = await PageAsync("/einkauf");
        Assert.DoesNotContain("Du kaufst hier ein", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz", html, StringComparison.Ordinal);
    }
}
