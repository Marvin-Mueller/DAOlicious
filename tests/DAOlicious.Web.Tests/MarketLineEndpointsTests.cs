using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The trip's stops and a market per line through the form posts (48b, docs/plans/multi-market-trip.md).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task A_line_goes_to_a_favourite_market_only_and_back_to_anywhere()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _ = _list.AddOwn("Reisnudeln");
        var key = ShoppingList.KeyOf("Reisnudeln");

        _ = await PostAsync(ShoppingMarketEndpoints.LineMarketPath, new() { ["key"] = key, ["market"] = "way/2" });
        Assert.Null(Assert.Single(_list.GetAll()).MarketId); // not a favourite

        _ = await PostAsync(ShoppingMarketEndpoints.LineMarketPath, new() { ["key"] = key, ["market"] = "node/1" });
        Assert.Equal("node/1", Assert.Single(_list.GetAll()).MarketId);

        _ = await PostAsync(ShoppingMarketEndpoints.LineMarketPath, new() { ["key"] = key, ["market"] = "" });
        Assert.Null(Assert.Single(_list.GetAll()).MarketId);
    }

    [Fact]
    public async Task Stops_are_added_made_current_and_removed_for_favourites_only()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["action"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["action"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/999", ["action"] = "add" });
        Assert.Equal(["node/1", "way/2"], _list.TripMarketIds());

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["action"] = "now" });
        Assert.Equal(["way/2", "node/1"], _list.TripMarketIds());

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["action"] = "remove" });
        Assert.Equal(["way/2"], _list.TripMarketIds());
    }
}
