using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The household's folder: file paths and the one gate its stores share (ADR 0027).</summary>
public sealed class HouseholdFolderTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-household-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void PathOf_PutsTheFileIntoTheFolder()
    {
        var household = new HouseholdFolder(_dir);

        Assert.Equal(Path.Combine(Path.GetFullPath(_dir), MealPlanStore.FileName), household.PathOf(MealPlanStore.FileName));
    }

    [Theory]
    [InlineData("../profiles.json")]
    [InlineData("sub/meal-plan.json")]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("sub\\meal-plan.json")]
    [InlineData("meal\0plan.json")]
    public void PathOf_RefusesAnythingButAPlainFileName(string name) =>
        _ = Assert.ThrowsAny<ArgumentException>(() => new HouseholdFolder(_dir).PathOf(name));

    [Fact]
    public void MealPlan_LivesInTheHouseholdFolder()
    {
        var household = new HouseholdFolder(_dir);

        Assert.True(new MealPlanStore(household).Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today));

        Assert.True(File.Exists(household.PathOf(MealPlanStore.FileName)));
    }

    [Fact]
    public async Task MealPlan_WaitsForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var plan = new MealPlanStore(household);

        await AssertWaitsForGate(
            household,
            // Re-entrant: a step that holds the gate can still change the store itself.
            whileHeld: () => _ = plan.Add(Today, MealSlot.Lunch, "salat", "Salat", "alle", Today),
            blocked: () => _ = plan.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today));

        Assert.Equal(2, plan.GetAll().Count);
    }

    [Fact]
    public async Task Groups_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var groups = new GroupStore(household.PathOf("groups.json"), household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => _ = groups.Save(null, "Zuhause", ["p1"], isDefault: true),
            blocked: () => _ = groups.Save(null, "Grosseltern", ["p2"], isDefault: false));

        Assert.Equal(["Zuhause", "Grosseltern"], groups.GetAll().Select(g => g.Name));
    }

    [Fact]
    public async Task MarketNotes_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var notes = new MarketNoteStore(household.PathOf(MarketNoteStore.FileName), household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => _ = notes.Add("m1", "Laktosefreier Rahm hinten links", null, Today.ToDateTime(TimeOnly.MinValue)),
            blocked: () => _ = notes.Add("m1", "Hafermilch beim Kaffee", null, Today.ToDateTime(TimeOnly.MinValue)));

        Assert.Equal(2, notes.For("m1").Count);
    }

    [Fact]
    public async Task ShareLink_WaitsForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var share = new ShoppingShareStore(household.PathOf(ShoppingShareStore.FileName), TimeProvider.System, household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => share.Prepare("de"),
            blocked: () => share.Activate("de"));

        var active = Assert.IsType<ShoppingShare>(share.Current());
        Assert.True(share.IsValid(active.Token));
    }

    [Fact]
    public async Task Prices_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var prices = new ShoppingPriceStore(household.PathOf(ShoppingPriceStore.FileName), household.Gate);
        var at = new DateTimeOffset(Today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        await AssertWaitsForGate(
            household,
            whileHeld: () => _ = prices.Note([("Reis", "2.40")], "Migros Bern", at),
            blocked: () => _ = prices.Note([("Hafermilch", "1.95")], "Migros Bern", at));

        Assert.Equal(2, prices.All().Count);
    }

    [Fact]
    public async Task ShoppingListAndTrip_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var list = new ShoppingListStore(household.PathOf(ShoppingListStore.FileName), household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => _ = list.AddOwn("Reis"),
            blocked: () => list.ChooseTrip("node/1"));

        Assert.Equal("Reis", Assert.Single(list.GetAll()).Name);
        Assert.Equal("node/1", list.TripMarketId());
    }

    [Fact]
    public async Task Markets_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var markets = new MarketStore(
            household.PathOf(MarketStore.FileName), household.PathOf(MarketStore.FavouritesFileName), household.Gate);
        _ = Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(markets.MarketsPath, MarketStoreTests.SampleJson);

        await AssertWaitsForGate(
            household,
            whileHeld: () => markets.ToggleFavourite("node/1"),
            blocked: () => markets.ToggleFavourite("way/2"));

        Assert.Equal(["node/1", "way/2"], markets.FavouriteIds().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RecipeExtras_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var extras = new RecipeExtrasStore(household.PathOf(RecipeExtrasStore.FileName), household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => extras.SetFavorite("gratin", favorite: true),
            blocked: () => extras.SetNote("gratin", "Mit Hafermilch"));

        var gratin = extras.Get("gratin");
        Assert.True(gratin.Favorite);
        Assert.Equal("Mit Hafermilch", gratin.Note);
    }

    [Fact]
    public async Task WalkOrders_WaitForTheHouseholdGate()
    {
        var household = new HouseholdFolder(_dir);
        var walks = new MarketWalkOrderStore(household.PathOf(MarketWalkOrderStore.FileName), household.Gate);

        await AssertWaitsForGate(
            household,
            whileHeld: () => walks.Move("node/1", "dairy", up: true),
            blocked: () => walks.Move("node/1", "dairy", up: true));

        Assert.Equal(["produce", "bakery", "pantry", "spices", "dairy", "drinks"], walks.For("node/1")!.Take(6));
    }

    /// <summary>
    /// Holds the gate on one thread (running <paramref name="whileHeld"/> inside it), checks that
    /// <paramref name="blocked"/> on another thread waits, then releases. The gate is always
    /// released, so a failing assertion never hangs the test run.
    /// </summary>
    private static async Task AssertWaitsForGate(HouseholdFolder household, Action whileHeld, Action blocked)
    {
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = Task.Factory.StartNew(
            () =>
            {
                lock (household.Gate)
                {
                    whileHeld();
                    held.Set();
                    release.Wait();
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
        try
        {
            Assert.True(held.Wait(TimeSpan.FromSeconds(10)));

            var waiting = Task.Run(blocked);
            await Task.Delay(200);
            Assert.False(waiting.IsCompleted);

            release.Set();
            await holder;
            await waiting;
        }
        finally
        {
            release.Set();
        }
    }
}
