using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The stored split of a trip between people shopping along (docs/features/shopping-together.md).</summary>
public sealed class ShoppingTogetherStoreTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly ShoppingPart[] TwoParts = [new("tom", ["produce", "bakery"]), new("ana", ["dairy"])];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-together-" + Guid.NewGuid().ToString("N"));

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
    public void A_split_needs_two_people_and_bumps_the_version()
    {
        var store = NewStore();
        Assert.False(store.StartTogether([new("tom", ["produce"])], Noon)); // alone

        var before = store.Version;
        Assert.True(store.StartTogether(TwoParts, Noon));

        Assert.NotEqual(before, store.Version);
        Assert.Equal(["tom", "ana"], store.Together(Noon)!.Parts.Select(p => p.PersonId));
        Assert.True(File.Exists(Path.Combine(_dir, ShoppingListStore.TogetherFileName)));
    }

    [Fact]
    public void Without_a_market_the_split_runs_until_one_is_chosen()
    {
        var store = NewStore();

        Assert.True(store.StartTogether(TwoParts, Noon));
        Assert.NotNull(store.Together(Noon));

        store.ChooseTrip("node/7");
        Assert.Null(store.Together(Noon));
    }

    [Fact]
    public void A_tap_moves_a_department_on_and_is_stored()
    {
        var store = NewStore();
        store.ChooseTrip("node/7");
        _ = store.StartTogether(TwoParts, Noon);

        store.MoveTogether("bakery", null, Noon.AddMinutes(5));

        var reread = new ShoppingListStore(Path.Combine(_dir, ShoppingListStore.FileName));
        Assert.Equal(["bakery", "dairy"], reread.Together(Noon.AddMinutes(5))!.Parts[1].Departments);
    }

    [Fact]
    public void The_split_ends_on_its_own_after_six_hours()
    {
        var store = NewStore();
        store.ChooseTrip("node/7");
        _ = store.StartTogether(TwoParts, Noon);

        Assert.NotNull(store.Together(Noon.AddHours(5)));
        Assert.Null(store.Together(Noon + ShoppingListStore.TogetherLifetime));
        store.MoveTogether("bakery", null, Noon.AddHours(7)); // nothing left to move
        Assert.Null(store.Together(Noon.AddHours(7)));
    }

    [Fact]
    public void Ending_emptying_the_list_or_changing_the_market_ends_the_split()
    {
        var store = NewStore();
        store.ChooseTrip("node/7");
        _ = store.StartTogether(TwoParts, Noon);
        store.EndTogether();
        Assert.Null(store.Together(Noon));

        _ = store.StartTogether(TwoParts, Noon);
        store.ChooseTrip("node/8");
        Assert.Null(store.Together(Noon));

        _ = store.StartTogether(TwoParts, Noon);
        _ = store.AddOwn("Brot");
        store.Clear();
        Assert.Null(store.Together(Noon));
    }

    [Fact]
    public void Ending_without_a_split_changes_nothing()
    {
        var store = NewStore();
        var before = store.Version;

        store.EndTogether();

        Assert.Equal(before, store.Version);
    }

    [Fact]
    public void Shoppers_are_household_people_once_with_this_devices_person_first()
    {
        HashSet<string> known = ["tom", "ana", "kim"];

        var shoppers = ShoppingTogetherEndpoints.Shoppers(["ana", "stranger", "tom", "ana", "kim"], "tom", known);

        Assert.Equal(["tom", "ana", "kim"], shoppers);
        Assert.Equal(["ana", "kim"], ShoppingTogetherEndpoints.Shoppers(["ana", "kim"], "nobody", known));
    }

    [Fact]
    public void Open_lines_are_counted_per_department_in_walking_order()
    {
        var store = NewStore();
        _ = store.AddOwn("Brot", department: "bakery");
        _ = store.AddOwn("Milch", department: "dairy");
        _ = store.AddOwn("Joghurt", department: "dairy");
        _ = store.AddOwn("Salat", department: "produce");

        var open = ShoppingTogetherEndpoints.OpenByDepartment(store, ["dairy", "produce"]);

        Assert.Equal([("dairy", 2), ("produce", 1), ("bakery", 1)], open);
    }

    private static readonly ShoppingPart[] TwoMarkets = [new("tom", [], ["node/7"]), new("ana", [], ["node/8"])];

    [Fact]
    public void A_split_by_market_moves_markets_and_outlives_a_change_of_the_current_market()
    {
        var store = NewStore();
        store.ChooseTrip("node/7");
        store.AddTripStop("node/8");
        Assert.True(store.StartTogether(TwoMarkets, Noon, byMarket: true));

        store.MakeTripStopCurrent("node/8"); // "Jetzt hier": each of them is somewhere else anyway
        var split = store.Together(Noon);
        Assert.NotNull(split);
        Assert.True(split.ByMarket);

        store.MoveTogether("node/8", null, Noon);
        Assert.Equal(["node/8", "node/7"], store.Together(Noon)!.Parts[0].Markets);

        store.RemoveTripStop("node/7");
        store.RemoveTripStop("node/8"); // the trip ends, so does the split
        Assert.Null(store.Together(Noon));
    }

    [Fact]
    public void A_split_by_department_still_ends_when_the_current_market_changes()
    {
        var store = NewStore();
        store.ChooseTrip("node/7");
        store.AddTripStop("node/8");
        _ = store.StartTogether(TwoParts, Noon);

        store.MakeTripStopCurrent("node/8");

        Assert.Null(store.Together(Noon));
    }
}
