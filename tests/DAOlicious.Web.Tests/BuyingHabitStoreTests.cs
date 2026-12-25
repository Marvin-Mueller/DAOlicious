using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Restock lines that come by themselves, learnt from ticks and receipts (docs/features/restock.md point 7).</summary>
public sealed class BuyingHabitStoreTests : IDisposable
{
    private static readonly string Key = ShoppingList.KeyOf("Hafermilch");

    private readonly TestDataDir _dir = new("dao-habits-");
    private readonly DayClock _clock = new();
    private readonly HouseholdStores _stores;

    public BuyingHabitStoreTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _stores = new HouseholdStores("h1", new HouseholdFolder(_dir), _clock);
    }

    private ShoppingListStore List => _stores.ShoppingList;

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void BoughtEveryWeek_ComesBackByItself_Once()
    {
        BuyWeekly(4);

        _clock.Days = 26;
        Assert.Empty(List.GetAll());
        _clock.Days = 27;
        var line = Assert.Single(List.GetAll());
        Assert.Equal(("Hafermilch", Restock.Batch, "dairy", false), (line.Name, line.Batch, line.Department, line.Done));
        _ = Assert.Single(List.GetAll());
        Assert.Contains(BuyingHabitStore.FileName, DataFiles.NextToProfiles);
    }

    [Fact]
    public void Removed_StaysAway_AndUndoBringsItBack()
    {
        BuyWeekly(4);
        _clock.Days = 28;
        _ = Assert.Single(List.GetAll());

        List.RemoveOwn(Key);
        List.RemoveOwn(Key); // a repeated post is not a second refusal
        Assert.Empty(List.GetAll());
        Assert.Equal(1, Assert.Single(_stores.Habits.All()).Declined);

        Assert.True(List.RestoreOwn(Key));
        Assert.Equal(0, Assert.Single(_stores.Habits.All()).Declined);

        List.RemoveOwn(Key);
        _clock.Days = 34;
        _ = Assert.Single(List.GetAll());
        List.RemoveOwn(Key);
        _clock.Days = 41;
        Assert.Empty(List.GetAll());
    }

    [Fact]
    public void EmptyingTheList_DoesNotBringTheLineStraightBack()
    {
        BuyWeekly(4);
        _clock.Days = 28;
        _ = Assert.Single(List.GetAll());

        List.Clear();

        Assert.Empty(List.GetAll());
        Assert.Equal(0, Assert.Single(_stores.Habits.All()).Declined);
    }

    [Fact]
    public void TickedByMistake_IsNoPurchase()
    {
        _ = List.AddOwn("Hafermilch", department: "dairy");
        List.Toggle(Key);
        _ = Assert.Single(Assert.Single(_stores.Habits.All()).Bought);

        List.SetDone([(Key, false)]);

        Assert.Empty(Assert.Single(_stores.Habits.All()).Bought);
    }

    [Fact]
    public void Receipt_CountsOnItsOwnDay_AndNotTwiceWithTheTick()
    {
        _clock.Days = 7;
        _ = List.AddOwn("Hafermilch", department: "dairy");
        List.Toggle(Key);

        List.NoteBought(["Hafermilch", "Nicht auf der Liste", null], _clock.Today.AddDays(-1));
        List.NoteBought(["Hafermilch"], _clock.Today.AddDays(-7));

        var habit = Assert.Single(_stores.Habits.All());
        Assert.Equal([_clock.Today.AddDays(-7), _clock.Today], habit.Bought.Select(p => p.Day));
    }

    [Fact]
    public void UsedUpAtHome_ComesAtOnce()
    {
        BuyWeekly(4);
        _ = _stores.Pantry.Add("Hafermilch", "dairy", _clock.Today);
        Assert.Empty(List.GetAll());

        _ = _stores.Pantry.UseUp(Key);

        Assert.Equal(Restock.Batch, Assert.Single(List.GetAll()).Batch);
    }

    [Fact]
    public void AlwaysAtHome_SwitchedOff_StopsItToo()
    {
        BuyWeekly(4);
        Assert.True(_stores.Staples.Set("Hafermilch", "dairy", on: true));
        Assert.True(_stores.Staples.Set("Hafermilch", "dairy", on: false));

        _clock.Days = 28;

        Assert.Empty(List.GetAll());
    }

    /// <summary>Types the item in, ticks it off and tidies up, once a week from day 0.</summary>
    private void BuyWeekly(int times)
    {
        for (var i = 0; i < times; i++)
        {
            _clock.Days = i * 7;
            _ = List.AddOwn("Hafermilch", department: "dairy");
            List.SetDone([(Key, true)]);
            _ = List.TakeDone();
        }
    }

    private sealed class DayClock : TimeProvider
    {
        private static readonly DateTimeOffset Start = new(2026, 11, 7, 10, 0, 0, TimeSpan.Zero);

        public int Days { get; set; }

        public DateOnly Today => DateOnly.FromDateTime(GetUtcNow().UtcDateTime);

        public override DateTimeOffset GetUtcNow() => Start.AddDays(Days);
    }
}
