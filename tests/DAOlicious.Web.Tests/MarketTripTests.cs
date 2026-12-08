using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Where are you shopping?": order of the household's markets and the trip choice.</summary>
public sealed class MarketTripTests : IDisposable
{
    /// <summary>2026-12-07 is a Monday; 10:00 is within 08:00–20:00.</summary>
    private static readonly DateTime MondayTen = new(2026, 12, 7, 10, 0, 0);

    private static readonly MarketHours[] Weekdays8To20 =
        [.. Enumerable.Range(0, 5).Select(d => new MarketHours(d, "08:00", "20:00"))];

    private static readonly MarketHours[] SundayOnly = [new(6, "09:00", "12:00")];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-trip-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static Market M(string id, int? distance, IReadOnlyList<MarketHours>? hours, string? name = null) =>
        new(id, "migros", name ?? id, "", "", 47.0, 8.0, distance, Hours: hours, HoursComplete: hours is not null);

    [Fact]
    public void Order_OpenFirst_ThenUnknown_ThenClosed()
    {
        var closed = M("closed", 100, SundayOnly);
        var unknown = M("unknown", 200, null);
        var open = M("open", 900, Weekdays8To20);

        var order = MarketTrip.Order([closed, unknown, open], MondayTen);

        Assert.Equal(["open", "unknown", "closed"], order.Select(m => m.Id));
    }

    [Fact]
    public void Order_WithinAGroup_NearestFirst_WithoutDistanceLast_ThenByName()
    {
        var far = M("far", 1500, Weekdays8To20);
        var near = M("near", 300, Weekdays8To20);
        var b = M("b", null, Weekdays8To20, "Beta");
        var a = M("a", null, Weekdays8To20, "Alpha");

        var order = MarketTrip.Order([b, far, a, near], MondayTen);

        Assert.Equal(["near", "far", "a", "b"], order.Select(m => m.Id));
    }

    [Fact]
    public void Order_TheLastMarketLeadsItsGroup_ButAClosedOneStaysBehindOpenOnes()
    {
        var near = M("near", 300, Weekdays8To20);
        var last = M("last", 1500, Weekdays8To20);
        var closed = M("closed", 100, SundayOnly);

        Assert.Equal(["last", "near", "closed"], MarketTrip.Order([near, closed, last], MondayTen, "last").Select(m => m.Id));
        Assert.Equal(["near", "last", "closed"], MarketTrip.Order([near, closed, last], MondayTen, "closed").Select(m => m.Id));
        Assert.Equal(["near", "last", "closed"], MarketTrip.Order([near, closed, last], MondayTen, "gone").Select(m => m.Id));
    }

    [Fact]
    public void Store_RemembersTheMarketOfTheLastTrip_AfterItEnds()
    {
        var path = Path.Combine(_dir, ShoppingListStore.FileName);
        var list = new ShoppingListStore(path);
        Assert.Null(list.LastTripMarketId());

        _ = list.AddOwn("Reismilch");
        list.ChooseTrip("node/1");
        Assert.Equal("node/1", list.LastTripMarketId());

        list.Clear(); // the trip ends with the emptied list
        Assert.Null(list.TripMarketId());
        Assert.Equal("node/1", new ShoppingListStore(path).LastTripMarketId());

        list.ChooseTrip("node/2");
        list.ChooseTrip("node/2"); // "Nicht mehr hier" ends it too
        Assert.Null(list.TripMarketId());
        Assert.Equal("node/2", list.LastTripMarketId());
    }

    [Fact]
    public void Store_ReadsATripFileWrittenBeforeTheLastMarketWasKept()
    {
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, ShoppingListStore.TripFileName), """[{"marketId":"node/7"}]""");
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));

        Assert.Equal("node/7", list.TripMarketId());
        Assert.Equal("node/7", list.LastTripMarketId());
    }

    [Fact]
    public void Chosen_OnlyAmongTheFavourites()
    {
        Market[] favourites = [M("node/1", null, null), M("node/2", null, null)];

        Assert.Equal("node/2", MarketTrip.Chosen(favourites, "node/2")?.Id);
        Assert.Null(MarketTrip.Chosen(favourites, "node/9"));
        Assert.Null(MarketTrip.Chosen(favourites, null));
    }

    [Fact]
    public void Store_ChoosesSwitchesAndEndsTheTrip_EachWakingOpenLists()
    {
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        Assert.Null(list.TripMarketId());

        var v0 = list.Version;
        list.ChooseTrip("node/1");
        Assert.Equal("node/1", list.TripMarketId());
        Assert.NotEqual(v0, list.Version);

        list.ChooseTrip("node/2");
        Assert.Equal("node/2", list.TripMarketId());

        // The chosen market again ends the trip.
        list.ChooseTrip("node/2");
        Assert.Null(list.TripMarketId());

        var v1 = list.Version;
        list.ChooseTrip("");
        Assert.Equal(v1, list.Version);
    }

    [Fact]
    public void Store_TripIsShared_AndEndsWhenTheListIsEmptied()
    {
        var path = Path.Combine(_dir, ShoppingListStore.FileName);
        var list = new ShoppingListStore(path);
        _ = list.AddOwn("Reismilch");
        list.ChooseTrip("node/1");

        Assert.True(File.Exists(Path.Combine(_dir, ShoppingListStore.TripFileName)));
        Assert.Equal("node/1", new ShoppingListStore(path).TripMarketId());

        list.Clear();
        Assert.Null(list.TripMarketId());
        Assert.Empty(list.GetAll());
    }

    [Fact]
    public void Store_RemovingTickedLines_KeepsTheTrip()
    {
        var list = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        _ = list.AddOwn("Reismilch");
        list.ChooseTrip("node/1");

        list.RemoveDone();

        Assert.Equal("node/1", list.TripMarketId());
    }

    private static Market C(string id, string chain, int distance) =>
        new(id, chain, id, "", "", 47.0, 8.0, distance, Hours: Weekdays8To20, HoursComplete: true);

    private static readonly HashSet<string> MigrosOnly = new(["migros"], StringComparer.Ordinal);

    [Fact]
    public void Suggested_WithoutFavourites_TheNearestMarketsOfTheChosenChains()
    {
        Market[] nearby = [C("coop", "coop", 50), C("m4", "migros", 400), C("m1", "migros", 100), C("m3", "migros", 300), C("m2", "migros", 200)];

        var suggested = MarketTrip.Suggested([], nearby, MigrosOnly, MondayTen);

        Assert.Equal(["m1", "m2", "m3"], suggested.Select(m => m.Id));
    }

    [Fact]
    public void Suggested_NothingWithFavourites_WithoutASearch_OrWithoutAChosenChainNearby()
    {
        Market[] nearby = [C("coop", "coop", 50), C("m1", "migros", 100)];

        Assert.Empty(MarketTrip.Suggested([C("fav", "coop", 10)], nearby, MigrosOnly, MondayTen));
        Assert.Empty(MarketTrip.Suggested([], null, MigrosOnly, MondayTen));
        Assert.Empty(MarketTrip.Suggested([], nearby, new HashSet<string>(StringComparer.Ordinal), MondayTen));
        Assert.Empty(MarketTrip.Suggested([], nearby, new HashSet<string>(StringComparer.Ordinal) { "aldi" }, MondayTen));
    }
}
