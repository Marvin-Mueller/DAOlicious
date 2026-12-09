using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The household's weekly budget (wish 27b stage 2, docs/features/budget.md point 7).</summary>
public sealed class PlanSettingsStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dao-plan-settings-").FullName;

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void WithoutAFile_ThereIsNoBudget()
    {
        Assert.Null(new PlanSettingsStore(new HouseholdFolder(_dir)).Get().WeeklyBudget);
    }

    [Fact]
    public void TheBudgetIsKept_AndCanBeRemoved()
    {
        var store = new PlanSettingsStore(new HouseholdFolder(_dir));
        store.SetBudget(120.5m);

        Assert.Equal(120.5m, new PlanSettingsStore(new HouseholdFolder(_dir)).Get().WeeklyBudget);
        Assert.True(File.Exists(Path.Combine(_dir, PlanSettingsStore.FileName)));

        store.SetBudget(null);
        Assert.Null(new PlanSettingsStore(new HouseholdFolder(_dir)).Get().WeeklyBudget);
    }

    [Theory]
    [InlineData("120", "120")]
    [InlineData("120,50", "120.50")]
    [InlineData("CHF 85.25", "85.25")]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData("-5", "5")]
    [InlineData("zwanzig", null)]
    [InlineData("99999", null)]
    public void TypedBudgets_ReadLikePrices(string text, string? expected)
    {
        Assert.Equal(expected is null ? null : decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), PlanSettingsStore.ParseBudget(text));
    }

    [Fact]
    public void OverBudget_OnlyWithABudgetAndAnEstimableCost()
    {
        var week = new ShoppingCost(Sum: 132.3m, Priced: 8, Unpriced: 2, BasicsLeftOut: 0);

        Assert.Equal(12.3m, new PlanSettings(120m).Over(week));
        Assert.Null(new PlanSettings(150m).Over(week));
        Assert.Null(new PlanSettings().Over(week));
        Assert.Null(new PlanSettings(120m).Over(null));
        Assert.Null(new PlanSettings(10m).Over(week with { Priced = 1, Unpriced = 5 }));
    }

    [Fact]
    public void TheBudgetGoesIntoBackupAndExport()
    {
        Assert.Contains(PlanSettingsStore.FileName, DataFiles.NextToProfiles);
    }
}
