using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;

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
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = Task.Factory.StartNew(
            () =>
            {
                lock (household.Gate)
                {
                    // Re-entrant: a step that holds the gate can still change the store itself.
                    _ = plan.Add(Today, MealSlot.Lunch, "salat", "Salat", "alle", Today);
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

            var adding = Task.Run(() => plan.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today));
            await Task.Delay(200);
            Assert.False(adding.IsCompleted);

            release.Set();
            await holder;
            Assert.True(await adding);
            Assert.Equal(2, plan.GetAll().Count);
        }
        finally
        {
            release.Set();
        }
    }
}
