using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Opening the app in a shop: the places the phone compares with, and the arrival (docs/features/in-store.md).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task Places_name_the_open_lines_and_only_the_saved_markets_with_a_place()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("way/2");
        _ = _markets.AddOwn(OwnMarket.Create("Dorfladen", "", null, null, null)!); // by name alone
        _ = _list.AddOwn("Reisnudeln");
        _ = _list.AddOwn("Brot");
        _list.Toggle(ShoppingList.KeyOf("Brot"));

        using var json = JsonDocument.Parse(await PageAsync(ShoppingArrivalEndpoints.PlacesPath));

        Assert.Equal(1, json.RootElement.GetProperty("open").GetInt32());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("trip").ValueKind);
        var market = Assert.Single(json.RootElement.GetProperty("markets").EnumerateArray());
        Assert.Equal("way/2", market.GetProperty("id").GetString());
        Assert.Equal(47.38, market.GetProperty("lat").GetDouble());
        Assert.Equal(8.54, market.GetProperty("lon").GetDouble());
    }

    [Fact]
    public async Task A_market_that_is_closed_now_is_no_place_to_shop()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1"); // Monday 08:00 to 20:00
        var monday = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Unspecified);

        Assert.Empty(ShoppingArrivalEndpoints.Visitable(_markets.Favourites(), monday.AddHours(21)));
        _ = Assert.Single(ShoppingArrivalEndpoints.Visitable(_markets.Favourites(), monday.AddHours(12)));
    }

    [Fact]
    public async Task Arriving_starts_the_trip_and_arriving_again_does_not_end_it()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");

        _ = await PostAsync(ShoppingArrivalEndpoints.ArrivedPath, new() { ["id"] = "way/2" });
        Assert.Null(_list.TripMarketId()); // not one of the household's markets

        _ = await PostAsync(ShoppingArrivalEndpoints.ArrivedPath, new() { ["id"] = "node/1" });
        _ = await PostAsync(ShoppingArrivalEndpoints.ArrivedPath, new() { ["id"] = "node/1" });
        Assert.Equal("node/1", _list.TripMarketId());
    }

    [Fact]
    public async Task Arriving_at_a_later_stop_makes_it_the_current_one()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        _list.AddTripStop("node/1");
        _list.AddTripStop("way/2");

        _ = await PostAsync(ShoppingArrivalEndpoints.ArrivedPath, new() { ["id"] = "way/2" });

        Assert.Equal(["way/2", "node/1"], _list.TripMarketIds());
    }

    [Theory]
    [InlineData(5, "node/1")]
    [InlineData(45, "way/2")]
    public async Task Somebody_ticking_at_another_market_keeps_the_trip(int minutesAgo, string expected)
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        _list.ChooseTrip("node/1");
        var now = _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        Walks.Record([new WalkTick("node/1", "brot", "bakery", now.AddMinutes(-minutesAgo))]);

        _ = await PostAsync(ShoppingArrivalEndpoints.ArrivedPath, new() { ["id"] = "way/2" });

        Assert.Equal(expected, _list.TripMarketId());
    }
}
