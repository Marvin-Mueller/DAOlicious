using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>"Today at a glance": today's meals and fresh-buying reminders for the next days.</summary>
public sealed class TodayGlanceTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static PlannedMeal Meal(string id, string day, MealSlot slot = MealSlot.Dinner, string recipe = "r") =>
        new(id, DateOnly.Parse(day, CultureInfo.InvariantCulture), slot, recipe, recipe, "alle");

    [Fact]
    public void Today_OnlyTodaysMeals_BreakfastFirst()
    {
        var meals = TodayGlance.Today(
        [
            Meal("dinner", "2026-12-08"),
            Meal("yesterday", "2026-12-07"),
            Meal("breakfast", "2026-12-08", MealSlot.Breakfast),
            Meal("tomorrow", "2026-12-09"),
        ], Today);

        Assert.Equal(["breakfast", "dinner"], meals.Select(m => m.Id));
    }

    [Fact]
    public void Today_NothingPlanned_Empty() =>
        Assert.Empty(TodayGlance.Today([Meal("a", "2026-12-09")], Today));

    [Theory]
    [InlineData(MealSlot.Breakfast, 10, false)]
    [InlineData(MealSlot.Breakfast, 11, true)]
    [InlineData(MealSlot.Lunch, 14, false)]
    [InlineData(MealSlot.Lunch, 15, true)]
    [InlineData(MealSlot.Dinner, 23, false)]
    public void IsOver_OnceTheUsualTimeHasPassed(MealSlot meal, int hour, bool over) =>
        Assert.Equal(over, TodayGlance.IsOver(meal, new TimeOnly(hour, 0)));

    [Fact]
    public void FreshAhead_NextThreeDaysOnly_Ordered()
    {
        var meals = TodayGlance.FreshAhead(
        [
            Meal("today", "2026-12-08"),
            Meal("in4", "2026-12-12"),
            Meal("in3", "2026-12-11"),
            Meal("in1-dinner", "2026-12-09"),
            Meal("in1-lunch", "2026-12-09", MealSlot.Lunch),
            Meal("past", "2026-12-06"),
        ], Today, new Dictionary<string, LeftoverRole>());

        Assert.Equal(["in1-lunch", "in1-dinner", "in3"], meals.Select(m => m.Id));
    }

    [Fact]
    public void FreshAhead_LeftoversFromYesterday_Skipped()
    {
        var meals = TodayGlance.FreshAhead(
            [Meal("first", "2026-12-09", recipe: "fish"), Meal("second", "2026-12-10", recipe: "fish")],
            Today,
            new Dictionary<string, LeftoverRole> { ["first"] = LeftoverRole.CookedAhead, ["second"] = LeftoverRole.FromYesterday });

        Assert.Equal(["first"], meals.Select(m => m.Id));
    }

    [Fact]
    public void FreshAhead_MealsFromTheFreezer_Skipped()
    {
        var frozen = Meal("frozen", "2026-12-09") with { FromFreezer = true };

        Assert.Equal(["cooked"], TodayGlance.FreshAhead([frozen, Meal("cooked", "2026-12-10")], Today, new Dictionary<string, LeftoverRole>()).Select(m => m.Id));
    }
}
