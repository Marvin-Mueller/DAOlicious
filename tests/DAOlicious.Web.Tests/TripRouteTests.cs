using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The route through the trip's markets (48d, docs/features/multi-market-trip.md).</summary>
public sealed class TripRouteTests : IDisposable
{
    /// <summary>2026-12-07 is a Monday.</summary>
    private static readonly DateTime MondayTen = new(2026, 12, 7, 10, 0, 0);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-route-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static MarketHours[] Weekdays(string from, string to) =>
        [.. Enumerable.Range(0, 5).Select(d => new MarketHours(d, from, to))];

    private static Market M(string id, IReadOnlyList<MarketHours>? hours, double lat = 47.0, double lon = 8.0, string address = "") =>
        new(id, "migros", id, address, "", lat, lon, null, Hours: hours, HoursComplete: hours is not null);

    [Fact]
    public void Open_markets_closing_soonest_come_first_then_unknown_then_closed_by_opening()
    {
        var late = M("late", Weekdays("08:00", "21:00"));
        var early = M("early", Weekdays("08:00", "12:00"));
        var always = M("always", [.. Enumerable.Range(0, 7).Select(d => new MarketHours(d, "00:00", "24:00"))]);
        var unknown = M("unknown", null);
        var opensSoon = M("opens-soon", Weekdays("11:00", "18:00"));
        var opensLater = M("opens-later", Weekdays("14:00", "18:00"));

        var order = TripRoute.Order([opensLater, unknown, always, late, opensSoon, early], MondayTen);

        Assert.Equal(["early", "late", "always", "unknown", "opens-soon", "opens-later"], order.Select(m => m.Id));
    }

    [Fact]
    public void Markets_closing_at_the_same_time_go_nearest_next_and_keep_the_current_first()
    {
        var hours = Weekdays("08:00", "20:00");
        var current = M("current", hours, 47.000, 8.000);
        var far = M("far", hours, 47.050, 8.000);
        var near = M("near", hours, 47.005, 8.000);
        var nowhere = M("nowhere", hours, 0, 0, "Dorfstrasse 1");

        var order = TripRoute.Order([current, far, nowhere, near], MondayTen);

        Assert.Equal(["current", "near", "far", "nowhere"], order.Select(m => m.Id));
        Assert.False(TripRoute.Reorders(order, MondayTen)); // stable: a fitting order stays
        Assert.True(TripRoute.Reorders([current, far, near], MondayTen));
    }

    [Fact]
    public void The_maps_link_holds_every_stop_in_order_the_last_as_destination()
    {
        var a = M("a", null, 47.1, 8.2);
        var b = M("b", null, 0, 0, "Bahnhofstrasse 1, Zürich");
        var c = M("c", null, 47.3, 8.5);

        Assert.Null(TripRoute.MapsUrl([a]));
        var url = TripRoute.MapsUrl([a, b, c])!.AbsoluteUri;

        Assert.StartsWith("https://maps.apple.com/directions?destination=47.3%2C8.5", url, StringComparison.Ordinal);
        Assert.EndsWith("&waypoint=47.1%2C8.2&waypoint=Bahnhofstrasse%201%2C%20Z%C3%BCrich", url, StringComparison.Ordinal);
        Assert.Equal("c", TripRoute.Place(M("c", null, 0, 0))); // no place, no address: the name
    }

    [Fact]
    public void Reorder_takes_only_the_trips_own_stops()
    {
        _ = Directory.CreateDirectory(_dir);
        var store = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        store.AddTripStop("node/1");
        store.AddTripStop("node/2");
        store.AddTripStop("node/3");

        store.ReorderTrip(["node/2", "node/9", "node/1"]); // not the trip's stops: ignored
        store.ReorderTrip(["node/2"]);
        Assert.Equal(["node/1", "node/2", "node/3"], store.TripMarketIds());

        store.ReorderTrip(["node/3", "node/1", "node/2"]);
        Assert.Equal(["node/3", "node/1", "node/2"], store.TripMarketIds());
        Assert.Equal("node/3", store.TripMarketId());
    }

    [Fact]
    public void Reorder_keeps_stops_the_order_leaves_out_at_the_end()
    {
        _ = Directory.CreateDirectory(_dir);
        var store = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        store.AddTripStop("node/1");
        store.AddTripStop("node/2");
        store.AddTripStop("node/3");

        // node/2 is no favourite any more, so the page orders only the other two.
        store.ReorderTrip(["node/3", "node/1"]);

        Assert.Equal(["node/3", "node/1", "node/2"], store.TripMarketIds());
        store.ReorderTrip(["node/1", "node/1"]); // duplicates: ignored
        Assert.Equal(["node/3", "node/1", "node/2"], store.TripMarketIds());
    }

    [Fact]
    public void Without_any_known_hours_the_card_offers_no_reorder()
    {
        var a = M("a", null, 47.000, 8.000);
        var far = M("far", null, 47.050, 8.000);
        var near = M("near", null, 47.005, 8.000);

        Assert.NotEqual(["a", "far", "near"], TripRoute.Order([a, far, near], MondayTen).Select(m => m.Id)); // distance alone would reorder
        Assert.False(TripRoute.Reorders([a, far, near], MondayTen));
        Assert.True(TripRoute.Reorders([a, far, M("open", Weekdays("08:00", "11:00"), 47.005, 8.000)], MondayTen));
    }

    [Fact]
    public void A_sections_cost_counts_its_open_lines_at_that_markets_prices_first()
    {
        _ = Directory.CreateDirectory(_dir);
        var prices = new ShoppingPriceStore(Path.Combine(_dir, ShoppingPriceStore.FileName));
        var at = DateTimeOffset.UtcNow;
        _ = prices.Note([("Reisnudeln", "3.00"), ("Kokosmilch", "2.10")], "Migros", at);
        _ = prices.Note([("Reisnudeln", "2.40")], "Coop", at);
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        _ = list.AddOwn("Reisnudeln");
        _ = list.AddOwn("Kokosmilch");
        _ = list.AddOwn("Brot");
        var lines = ShoppingList.Merge(list.GetAll());
        var section = new ShoppingSection("node/2", true, lines, []);

        Assert.Equal((4.50m, 2, 3), SectionCost.Of(prices, section, "Coop"));
        Assert.Equal((5.10m, 2, 3), SectionCost.Of(prices, section, "Migros"));
        Assert.Equal((9.60m, 4, 6), SectionCost.Add([(4.50m, 2, 3), (5.10m, 2, 3)]));
    }
}
