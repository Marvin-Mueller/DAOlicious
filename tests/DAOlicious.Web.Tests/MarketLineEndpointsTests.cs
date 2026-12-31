using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The trip's stops and a market per line through the form posts (48b, docs/features/multi-market-trip.md).</summary>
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
    public async Task A_line_moved_offline_syncs_with_the_ticks_for_favourite_markets_only()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _ = _list.AddOwn("Reisnudeln");
        _ = _list.AddOwn("Brot");
        _ = _list.SetLineMarket(ShoppingList.KeyOf("Brot"), "node/1");
        KeyValuePair<string, string>[] fields = [
            new("key", ShoppingList.KeyOf("Brot")), new("done", "true"),
            new("marketKey", ShoppingList.KeyOf("Reisnudeln")), new("market", "node/1"),
            new("marketKey", ShoppingList.KeyOf("Brot")), new("market", ""),
            new("marketKey", ShoppingList.KeyOf("Weg")), new("market", "node/1"),
        ];

        var first = await PostFieldsAsync(ShoppingEndpoints.SyncPath, fields);
        var again = await PostFieldsAsync(ShoppingEndpoints.SyncPath, fields);
        var notFavourite = await PostFieldsAsync(ShoppingEndpoints.SyncPath,
            [new("marketKey", ShoppingList.KeyOf("Reisnudeln")), new("market", "way/2")]);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, notFavourite.StatusCode);
        var all = _list.GetAll();
        Assert.Equal(["node/1", null], all.Select(e => e.MarketId));
        Assert.Equal([false, true], all.Select(e => e.Done));
        Assert.Null(all[1].BoughtAt); // moved first, then ticked: not bought at the old market
    }

    [Fact]
    public async Task An_offline_market_move_without_its_market_is_rejected()
    {
        _ = _list.AddOwn("Reisnudeln");

        var resp = await PostFieldsAsync(ShoppingEndpoints.SyncPath, [new("marketKey", ShoppingList.KeyOf("Reisnudeln"))]);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Stops_are_added_made_current_and_removed_for_favourites_only()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["step"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["step"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/999", ["step"] = "add" });
        Assert.Equal(["node/1", "way/2"], _list.TripMarketIds());

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["step"] = "now" });
        Assert.Equal(["way/2", "node/1"], _list.TripMarketIds());

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["step"] = "remove" });
        Assert.Equal(["way/2"], _list.TripMarketIds());
    }

    [Fact]
    public async Task Always_there_moves_the_items_product_to_that_market()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        _ = _list.AddOwn("Reisnudeln");
        var key = ShoppingList.KeyOf("Reisnudeln");
        _ = await PostAsync(ShoppingEndpoints.ProductPath, new() { ["name"] = "Reisnudeln", ["product"] = "Thai Kitchen", ["market"] = "node/1" });

        _ = await PostAsync(ShoppingMarketEndpoints.LineMarketPath, new() { ["key"] = key, ["market"] = "way/2", ["always"] = "1" });

        Assert.Equal("way/2", Assert.Single(_list.GetAll()).MarketId);
        var product = ShoppingProductStore.For(new ShoppingProductStore(new Household.HouseholdFolder(_dir)).All(), "Reisnudeln");
        Assert.Equal("Thai Kitchen", product?.Product);
        Assert.Equal("Coop City", product?.Market);
    }

    [Fact]
    public async Task Two_markets_on_the_trip_split_the_list_and_the_share_text_by_market()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        _ = _list.AddOwn("Reisnudeln");
        _ = _list.AddOwn("Brot");
        _ = _list.SetLineMarket(ShoppingList.KeyOf("Reisnudeln"), "way/2");

        var single = await PageAsync("/shopping");
        Assert.DoesNotContain("market-section__head", single, StringComparison.Ordinal);
        Assert.DoesNotContain("Wo kaufen?", single, StringComparison.Ordinal);

        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "node/1", ["step"] = "add" });
        _ = await PostAsync(ShoppingMarketEndpoints.StopPath, new() { ["id"] = "way/2", ["step"] = "add" });
        var html = await PageAsync("/shopping");

        Assert.Contains("market-section__head", html, StringComparison.Ordinal);
        Assert.Contains("Danach", html, StringComparison.Ordinal);
        Assert.Contains("Jetzt hier", html, StringComparison.Ordinal);
        Assert.Contains("Wo kaufen?", html, StringComparison.Ordinal);
        Assert.Contains("Migros Limmatplatz:\n- Brot", html, StringComparison.Ordinal);
        Assert.Contains("Coop City:\n- Reisnudeln", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("Brot</span>", StringComparison.Ordinal) < html.IndexOf("Reisnudeln</span>", StringComparison.Ordinal));
    }
}
