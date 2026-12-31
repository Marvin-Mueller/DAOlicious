using DAOlicious.Data;
using DAOlicious.Web.History;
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
    public void LineThatCameByItself_IsInTheHistory_Once()
    {
        BuyWeekly(4);
        _clock.Days = 28;
        _ = List.GetAll();
        _ = List.GetAll();

        var entry = Assert.Single(_stores.History.Recent(_clock.GetUtcNow()));
        Assert.Equal((HistorySource.Restock, "list"), (entry.Source, Assert.Single(entry.Changes).Store));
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

        _ = List.NoteBought(["Hafermilch", "Nicht auf der Liste", null], _clock.Today.AddDays(-1));
        _ = List.NoteBought(["Hafermilch"], _clock.Today.AddDays(-7));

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

    [Fact]
    public void BoughtOnTheDayItIsOffered_StaysWeekly()
    {
        BuyWeekly(4);
        for (var day = 22; day < 120; day++)
        {
            _clock.Days = day;
            if (List.GetAll().Count > 0)
            {
                List.Toggle(Key);
                _ = List.TakeDone();
            }
        }

        Assert.Equal(7, BuyingHabits.Rhythm(Assert.Single(_stores.Habits.All())));
    }

    [Fact]
    public void TickedOffline_CountsOnItsOwnDay_AndTooOldNotAtAll()
    {
        _clock.Days = 10;
        _ = List.AddOwn("Hafermilch");
        _ = List.AddOwn("Reis");

        List.SetDone([(Key, true), (ShoppingList.KeyOf("Reis"), true)], new Dictionary<string, TimeSpan>
        {
            [Key] = TimeSpan.FromDays(2),
            [ShoppingList.KeyOf("Reis")] = ShoppingWalks.MaxAge + TimeSpan.FromMilliseconds(1),
        });

        var habit = Assert.Single(_stores.Habits.All());
        Assert.Equal((Key, _clock.Today.AddDays(-2)), (habit.Key, Assert.Single(habit.Bought).Day));
    }

    [Fact]
    public void AFailedRestockWrite_StillShowsTheList()
    {
        BuyWeekly(4);
        _ = List.AddOwn("Reis");
        _clock.Days = 28;
        // A folder where the temporary file goes makes every write of the list fail.
        var blocked = Directory.CreateDirectory(List.FilePath + ".tmp");

        Assert.Equal("Reis", Assert.Single(List.GetAll()).Name);

        blocked.Delete();
        Assert.Equal(2, List.GetAll().Count);
    }

    [Fact]
    public void UsedUpWhileCooking_ALearnedItemIsNamedToo_AndUndoTakesItOffTheListAgain()
    {
        BuyWeekly(4);
        _ = _stores.Pantry.Add("Hafermilch", "dairy", _clock.Today);
        ShoppingEntry[] cooked = [new("c1", "Hafermilch", null, null, null, [], false, null, null, false)];

        var (takes, restocked) = _stores.Pantry.TakeOut(cooked, new HashSet<string> { Key }, _clock.Today);

        Assert.Equal(["Hafermilch"], restocked.Select(s => s.Name));
        Assert.Equal("Hafermilch", Assert.Single(List.GetAll()).Name);

        _stores.Pantry.PutBack(takes, [.. restocked.Select(s => s.Key)], _clock.Today);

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
