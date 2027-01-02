using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Fill the week" within the weekly budget (docs/features/budget.md point 8).</summary>
public sealed class WeekFillBudgetTests
{
    /// <summary>A Wednesday: five evenings are open (Wed to Sun).</summary>
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(string id, Verdict verdict = Verdict.Green, string tag = "hauptgericht") =>
        new(id, id, "manual", verdict, false, [], Tags: [tag]);

    private static WeekFillBudget Budget(decimal budget, Dictionary<string, decimal?> costs, decimal planned = 0) =>
        new(budget, planned, (r, _) => costs.GetValueOrDefault(r.Id));

    private static List<string> Ids(WeekFillResult result) => [.. result.Picks.Select(p => p.Recipe.Id)];

    [Fact]
    public void WithoutBudget_FillIsUnchanged()
    {
        RecipeListItem[] recipes = [Recipe("a"), Recipe("b"), Recipe("c")];

        var plain = WeekFill.Suggest(recipes, NoExtras, [], Monday, Today);
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today);

        Assert.Equal(plain, fill.Picks);
        Assert.False(fill.StoppedAtBudget);
    }

    [Fact]
    public void WithBudget_CheaperFirst_WithinTheSameCategory()
    {
        RecipeListItem[] recipes = [Recipe("dear"), Recipe("cheap"), Recipe("middle")];

        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today,
            budget: Budget(1000, new() { ["dear"] = 30, ["cheap"] = 8, ["middle"] = 15 }));

        Assert.Equal(["cheap", "middle", "dear"], Ids(fill));
        Assert.False(fill.StoppedAtBudget);
    }

    [Fact]
    public void EachEvening_CostsWhatItsOwnPeopleEat()
    {
        RecipeListItem[] recipes = [Recipe("a"), Recipe("b")];

        // Three eat on the first evening, one on the others: 30 + 10 fit, 30 twice would not.
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today, budget: new WeekFillBudget(40, 0, (_, day) => day == Today ? 30 : 10));

        Assert.Equal(2, fill.Picks.Count);
        Assert.False(fill.StoppedAtBudget);
    }

    [Fact]
    public void Cost_NeverRanksALighterCategoryAboveAMainDish()
    {
        RecipeListItem[] recipes = [Recipe("soup", tag: "suppe"), Recipe("main")];

        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today,
            budget: Budget(1000, new() { ["soup"] = 2, ["main"] = 40 }));

        Assert.Equal(["main", "soup"], Ids(fill));
    }

    [Fact]
    public void Cost_NeverRanksYellowFavouriteAboveGreenOne()
    {
        RecipeListItem[] recipes = [Recipe("yellow", Verdict.Yellow), Recipe("green")];
        var robin = new PersonProfile("r", "Robin", IntoleranceSettings.Default);
        var rated = new DateOnly(2026, 11, 1);
        var extras = new Dictionary<string, RecipeExtras>(StringComparer.Ordinal)
        {
            ["yellow"] = new("yellow", Ratings: [new RatingEntry(robin.Id, 5, rated)]),
            ["green"] = new("green", Ratings: [new RatingEntry(robin.Id, 5, rated)]),
        };
        var mode = WeekFillMode.For(extras, [robin]);

        var fill = WeekFill.Fill(recipes, extras, [], Monday, Today, mode: mode,
            budget: Budget(1000, new() { ["yellow"] = 1, ["green"] = 50 }));

        Assert.Equal(["green", "yellow"], Ids(fill));
    }

    [Fact]
    public void StopsBeforeTheBudget_AndLeavesTheRestOpen()
    {
        RecipeListItem[] recipes = [Recipe("a"), Recipe("b"), Recipe("c"), Recipe("d")];

        // 30 already planned; 10 + 12 fit into 55, the next (14) would not.
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today,
            budget: Budget(55, new() { ["a"] = 10, ["b"] = 12, ["c"] = 14, ["d"] = 20 }, planned: 30));

        Assert.Equal(["a", "b"], Ids(fill));
        Assert.True(fill.StoppedAtBudget);
    }

    [Fact]
    public void ACheaperDishStepsIn_WhenTheSeasonalOneIsTooDear()
    {
        var december = new RecipeSeason(SeasonMask.Of([12]), new Dictionary<int, int>());
        RecipeListItem[] recipes = [Recipe("seasonal") with { Season = december }, Recipe("cheap"), Recipe("soup", tag: "suppe")];

        // The soup would fit too, but a lighter category never steps in for a main dish.
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today,
            budget: Budget(10, new() { ["seasonal"] = 30, ["cheap"] = 5, ["soup"] = 2 }));

        Assert.Equal(["cheap"], Ids(fill));
        Assert.True(fill.StoppedAtBudget);
    }

    [Fact]
    public void AWeekAlreadyOverBudget_PlansNothing()
    {
        var fill = WeekFill.Fill([Recipe("a")], NoExtras, [], Monday, Today,
            budget: Budget(20, new() { ["a"] = 5 }, planned: 25));

        Assert.Empty(fill.Picks);
        Assert.True(fill.StoppedAtBudget);
    }

    [Fact]
    public void UnknownCost_CountsAsTheMedianOfTheKnownOnes()
    {
        RecipeListItem[] recipes = [Recipe("unknown"), Recipe("cheap"), Recipe("middle"), Recipe("dear")];

        // Median of 5, 10 and 40 is 10: "unknown" ties with "middle" and is never first for missing prices.
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today,
            budget: Budget(1000, new() { ["cheap"] = 5, ["middle"] = 10, ["dear"] = 40 }));

        var ids = Ids(fill);
        Assert.Equal("cheap", ids[0]);
        Assert.Equal("dear", ids[^1]);
    }

    [Fact]
    public void WithoutAnyKnownCost_TheOrderStays_AndTheFillDoesNotStop()
    {
        RecipeListItem[] recipes = [Recipe("a"), Recipe("b"), Recipe("c")];

        var plain = WeekFill.Suggest(recipes, NoExtras, [], Monday, Today);
        var fill = WeekFill.Fill(recipes, NoExtras, [], Monday, Today, budget: Budget(1, []));

        Assert.Equal(plain, fill.Picks);
        Assert.False(fill.StoppedAtBudget);
    }

    [Theory]
    [InlineData(new double[0], 0)]
    [InlineData(new[] { 7.0 }, 7)]
    [InlineData(new[] { 9.0, 1, 5 }, 5)]
    [InlineData(new[] { 4.0, 1, 3, 10 }, 3.5)]
    public void Median(double[] values, double expected) =>
        Assert.Equal((decimal)expected, WeekFillBudget.Median([.. values.Select(v => (decimal)v)]));
}
