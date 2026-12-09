using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>A trip through several markets and a market per line (48b, docs/features/multi-market-trip.md).</summary>
public sealed class ShoppingTripStopsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-stops-" + Guid.NewGuid().ToString("N"));

    private ShoppingListStore NewStore()
    {
        _ = Directory.CreateDirectory(_dir);
        return new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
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
    public void A_trip_file_from_before_is_read_as_one_stop()
    {
        var store = NewStore();
        File.WriteAllText(Path.Combine(_dir, ShoppingListStore.TripFileName), """[{"marketId":"node/1","lastMarketId":null}]""");

        Assert.Equal(["node/1"], store.TripMarketIds());
        Assert.Equal("node/1", store.TripMarketId());
    }

    [Fact]
    public void Also_here_appends_and_here_replaces_the_current_market()
    {
        var store = NewStore();
        store.AddTripStop("node/1"); // no trip yet: becomes the current one
        store.AddTripStop("node/2");
        store.AddTripStop("node/2"); // already on the trip
        Assert.Equal(["node/1", "node/2"], store.TripMarketIds());

        // "Hier einkaufen" replaces the current market and keeps the later stops.
        store.ChooseTrip("node/3");
        Assert.Equal(["node/3", "node/2"], store.TripMarketIds());
        store.ChooseTrip("node/2");
        Assert.Equal(["node/2"], store.TripMarketIds());
    }

    [Fact]
    public void Now_here_sends_the_market_you_were_at_to_the_end()
    {
        var store = NewStore();
        store.ChooseTrip("node/1");
        store.AddTripStop("node/2");
        store.AddTripStop("node/3");

        store.MakeTripStopCurrent("node/2");

        Assert.Equal(["node/2", "node/3", "node/1"], store.TripMarketIds());
    }

    [Fact]
    public void Leaving_the_current_market_moves_on_and_the_last_one_ends_the_trip()
    {
        var store = NewStore();
        store.ChooseTrip("node/1");
        store.AddTripStop("node/2");

        store.ChooseTrip("node/1"); // "Nicht mehr hier"
        Assert.Equal(["node/2"], store.TripMarketIds());

        store.RemoveTripStop("node/2");
        Assert.Empty(store.TripMarketIds());
        Assert.Null(store.TripMarketId());
        Assert.Equal("node/2", store.LastTripMarketId());
    }

    [Fact]
    public void A_split_for_shopping_together_ends_only_when_the_current_market_changes()
    {
        var store = NewStore();
        var noon = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        store.ChooseTrip("node/1");
        Assert.True(store.StartTogether([new("tom", ["produce"]), new("ana", ["dairy"])], noon));

        store.AddTripStop("node/2");
        Assert.NotNull(store.Together(noon));

        store.MakeTripStopCurrent("node/2");
        Assert.Null(store.Together(noon));
    }

    [Fact]
    public void A_line_market_is_set_for_every_entry_and_new_entries_join_it()
    {
        var store = NewStore();
        Assert.True(store.AddOwn("Reisnudeln"));
        Assert.False(store.SetLineMarket("TOFU", "node/2"));
        Assert.True(store.SetLineMarket("REISNUDELN", "node/2"));

        store.SetRecipe("r1", [new ShoppingEntry("e1", "reisnudeln", 200, "g", null, [], false, "r1", "Pad Thai", false)]);
        Assert.True(store.AddOwn("Reisnudeln"));

        Assert.All(store.GetAll(), e => Assert.Equal("node/2", e.MarketId));
        Assert.Equal("node/2", Assert.Single(ShoppingList.Merge(store.GetAll())).MarketId);

        var version = store.Version;
        Assert.True(store.SetLineMarket("REISNUDELN", "node/2")); // unchanged: no write
        Assert.Equal(version, store.Version);
        Assert.True(store.SetLineMarket("REISNUDELN", null));
        Assert.All(store.GetAll(), e => Assert.Null(e.MarketId));
    }

    [Fact]
    public void A_new_line_starts_at_its_usual_market_but_anywhere_chosen_on_the_list_stays()
    {
        _ = Directory.CreateDirectory(_dir);
        var store = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName))
        {
            UsualMarket = key => key == ShoppingList.KeyOf("Reisnudeln") ? "node/2" : null,
        };

        _ = store.AddOwn("Reisnudeln");
        _ = store.AddOwn("Brot");
        Assert.Equal("node/2", store.GetAll().Single(e => e.Name == "Reisnudeln").MarketId);
        Assert.Null(store.GetAll().Single(e => e.Name == "Brot").MarketId);

        _ = store.SetLineMarket(ShoppingList.KeyOf("Reisnudeln"), "");
        _ = store.AddOwn("Reisnudeln");
        Assert.All(store.GetAll().Where(e => e.Name == "Reisnudeln"), e => Assert.Null(e.MarketId));
    }
}
