using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The learnt walk through a store in the household's files (ADR 0079).</summary>
public sealed class MarketWalkLearningStoreTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-walk-learn-" + Guid.NewGuid().ToString("N"));
    private readonly MarketWalkOrderStore _store;

    public MarketWalkLearningStoreTests()
    {
        _store = new MarketWalkOrderStore(Path.Combine(_dir, MarketWalkOrderStore.FileName));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>Two trips that walk the dairy before the bakery before the fruit.</summary>
    private void TwoTrips(string market = "node/1")
    {
        foreach (var day in new[] { 0, 7 })
        {
            _store.Record([
                new WalkTick(market, "MILCH", "dairy", Start.AddDays(day)),
                new WalkTick(market, "BROT", "bakery", Start.AddDays(day).AddMinutes(5)),
                new WalkTick(market, "ÄPFEL", "produce", Start.AddDays(day).AddMinutes(10)),
            ]);
        }
    }

    [Fact]
    public void Ticks_teach_the_order_of_their_market_only()
    {
        TwoTrips();

        var again = new MarketWalkOrderStore(_store.FilePath);
        var order = again.For("node/1");
        Assert.NotNull(order);
        Assert.Equal(["dairy", "bakery", "produce"], order.Where(d => d is "dairy" or "bakery" or "produce"));
        Assert.Equal(2, again.Learned("node/1").Trips);
        Assert.Null(again.For("way/2"));
        Assert.Null(again.Manual("node/1"));
        Assert.True(File.Exists(Path.Combine(_dir, MarketWalkOrderStore.WalksFileName)));
    }

    [Fact]
    public void Ticks_without_a_market_order_the_list_without_one()
    {
        TwoTrips(market: "");

        Assert.NotNull(_store.For(null));
        Assert.Null(_store.For("node/1"));
    }

    [Fact]
    public void A_sync_sent_twice_records_each_tick_once()
    {
        TwoTrips();
        TwoTrips();

        Assert.Equal(2, _store.Learned("node/1").Trips);
        Assert.Equal(6, File.ReadAllText(Path.Combine(_dir, MarketWalkOrderStore.WalksFileName)).Split("\"item\"").Length - 1);
    }

    [Fact]
    public void A_hand_set_order_wins_and_starts_from_the_learnt_one()
    {
        TwoTrips();
        List<string> expected = [.. _store.For("node/1")!];
        var at = expected.IndexOf("bakery");
        (expected[at - 1], expected[at]) = (expected[at], expected[at - 1]);

        _store.Move("node/1", "bakery", up: true);

        var manual = _store.Manual("node/1");
        Assert.NotNull(manual);
        Assert.Equal(expected, manual);
        Assert.Equal(manual, _store.For("node/1"));

        _store.Reset("node/1");
        Assert.Equal(["dairy", "bakery", "produce"], _store.For("node/1")!.Where(d => d is "dairy" or "bakery" or "produce"));
    }

    [Fact]
    public void Ticking_back_drops_the_latest_tick_only()
    {
        TwoTrips();

        _store.Untick(["ÄPFEL"], Start.AddDays(7).AddMinutes(12));

        var learned = _store.Learned("node/1");
        Assert.Equal(1, learned.Trips); // the second trip has two lines left
        Assert.True(learned.Items.ContainsKey("ÄPFEL"));
    }

    [Fact]
    public void Forget_drops_the_ticks_of_one_market()
    {
        TwoTrips();
        TwoTrips("way/2");

        _store.Forget("node/1");

        Assert.Equal(0, _store.Learned("node/1").Trips);
        Assert.Equal(2, _store.Learned("way/2").Trips);
    }

    [Fact]
    public void Aisles_are_kept_per_market_and_item_and_cleared_when_empty()
    {
        _store.SetAisle("node/1", "Reis", "  4 ", Start);
        _store.SetAisle("node/1", "Mehl", new string('x', MarketWalkOrderStore.MaxAisleLength + 1), Start);

        Assert.Equal("4", _store.Aisles("node/1")[ShoppingList.KeyOf("Reis")]);
        _ = Assert.Single(_store.Aisles("node/1"));
        Assert.Empty(_store.Aisles("way/2"));

        _store.SetAisle("node/1", "reis", "", Start);
        Assert.Empty(_store.Aisles("node/1"));
    }

    [Fact]
    public void The_tick_log_keeps_the_newest_ticks_per_market()
    {
        _store.Record(Enumerable.Range(0, MarketWalkOrderStore.MaxTicksPerMarket + 10)
            .Select(i => new WalkTick("node/1", "ITEM " + i, "pantry", Start.AddMinutes(i))));

        var text = File.ReadAllText(Path.Combine(_dir, MarketWalkOrderStore.WalksFileName));
        Assert.Equal(MarketWalkOrderStore.MaxTicksPerMarket, text.Split("\"item\"").Length - 1);
        Assert.DoesNotContain("\"ITEM 0\"", text, StringComparison.Ordinal);
    }
}

/// <summary>Ticks, aisles and forgetting through the shopping page (ADR 0079).</summary>
public sealed partial class MarketEndpointsTests
{
    private void ThreeLines()
    {
        _ = _list.AddOwn("Milch");
        _ = _list.AddOwn("Brot");
        _ = _list.AddOwn("Reis");
    }

    [Fact]
    public async Task Ticks_sent_with_how_long_ago_are_learnt_for_the_trip_market()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _ = await PostAsync(ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        ThreeLines();
        string[] keys = [ShoppingList.KeyOf("Reis"), ShoppingList.KeyOf("Brot"), ShoppingList.KeyOf("Milch")];
        List<KeyValuePair<string, string>> fields = [];
        for (var i = 0; i < keys.Length; i++)
        {
            fields.AddRange([new("key", keys[i]), new("done", "true"), new("walkKey", keys[i]), new("walkAgo", ((3 - i) * 240_000).ToString(System.Globalization.CultureInfo.InvariantCulture))]);
        }

        var resp = await PostFieldsAsync(ShoppingEndpoints.SyncPath, fields);

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        var learned = Walks.Learned("node/1");
        Assert.Equal(1, learned.Trips);
        Assert.True(learned.Items[keys[0]] < learned.Items[keys[2]]);
    }

    [Fact]
    public async Task A_walk_without_its_times_is_rejected()
    {
        ThreeLines();

        var resp = await PostFieldsAsync(ShoppingEndpoints.SyncPath, [new("walkKey", ShoppingList.KeyOf("Reis"))]);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task An_aisle_written_down_is_offered_in_the_item_sheet()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _ = await PostAsync(ShoppingEndpoints.TripPath, new() { ["id"] = "node/1" });
        ThreeLines();

        _ = await PostAsync(ShoppingWalkEndpoints.AislePath, new() { ["id"] = "node/1", ["key"] = ShoppingList.KeyOf("Reis"), ["aisle"] = "4" });
        _ = await PostAsync(ShoppingWalkEndpoints.AislePath, new() { ["id"] = "way/2", ["key"] = ShoppingList.KeyOf("Brot"), ["aisle"] = "9" });

        var html = await PageAsync("/shopping");
        Assert.Contains("data-move-aisle=\"4\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-move-aisle=\"9\"", html, StringComparison.Ordinal);
        Assert.Contains("data-aisle-field", html, StringComparison.Ordinal);
    }
}
