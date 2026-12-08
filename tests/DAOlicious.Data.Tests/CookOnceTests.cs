using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Cook once, eat twice: leftover meals are cooked and bought with the day before.</summary>
public sealed class CookOnceTests
{
    private static PlannedMeal Meal(string id, string recipe, string day, bool leftovers = false, MealSlot slot = MealSlot.Dinner) =>
        new(id, DateOnly.Parse(day, CultureInfo.InvariantCulture), slot, recipe, recipe, "alle", leftovers);

    [Fact]
    public void CanBeLeftovers_OnlyWithTheSameDishTheDayBefore()
    {
        var monday = Meal("a", "chili", "2026-12-07");
        var tuesday = Meal("b", "chili", "2026-12-08");
        var thursday = Meal("c", "chili", "2026-12-10");
        PlannedMeal[] plan = [monday, tuesday, thursday, Meal("d", "curry", "2026-12-09")];

        Assert.False(CookOnce.CanBeLeftovers(monday, plan));
        Assert.True(CookOnce.CanBeLeftovers(tuesday, plan));
        Assert.False(CookOnce.CanBeLeftovers(thursday, plan));
    }

    [Fact]
    public void CookedIn_MarkedMealPointsToTheDayBefore()
    {
        var cookedIn = CookOnce.CookedIn([Meal("a", "chili", "2026-12-07"), Meal("b", "chili", "2026-12-08", leftovers: true)]);

        Assert.Equal("a", Assert.Single(cookedIn).Value.Id);
        Assert.True(cookedIn.ContainsKey("b"));
    }

    [Fact]
    public void CookedIn_MarkWithoutTheDishTheDayBefore_CountsAsNormalMeal()
    {
        // The first day was removed after marking: the mark is ignored, the meal is cooked.
        Assert.Empty(CookOnce.CookedIn([Meal("b", "chili", "2026-12-08", leftovers: true), Meal("c", "curry", "2026-12-07")]));
    }

    [Fact]
    public void CookedIn_RunOfLeftovers_LeadsBackToTheCookingDay()
    {
        var cookedIn = CookOnce.CookedIn(
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-08", leftovers: true),
            Meal("c", "chili", "2026-12-09", leftovers: true),
        ]);

        Assert.Equal("a", cookedIn["b"].Id);
        Assert.Equal("a", cookedIn["c"].Id);
    }

    [Fact]
    public void CookedIn_DishTwiceTheDayBefore_LaterMealCooks()
    {
        var cookedIn = CookOnce.CookedIn(
        [
            Meal("lunch", "chili", "2026-12-07", slot: MealSlot.Lunch),
            Meal("dinner", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-08", leftovers: true),
        ]);

        Assert.Equal("dinner", cookedIn["b"].Id);
    }

    [Fact]
    public void Cookings_LeftoversJoinTheirCookingDay()
    {
        var monday = Meal("a", "chili", "2026-12-07");
        var tuesday = Meal("b", "chili", "2026-12-08", leftovers: true);
        var other = Meal("c", "curry", "2026-12-08");
        PlannedMeal[] plan = [monday, tuesday, other];

        var cookings = CookOnce.Cookings(plan, plan);

        Assert.Equal(["a", "c"], cookings.Select(c => c.Meal.Id));
        Assert.Equal("b", Assert.Single(cookings[0].Leftovers).Id);
        Assert.Empty(cookings[1].Leftovers);
    }

    [Fact]
    public void Cookings_CookingDayNotShown_LeftoversAreNotBoughtAgain()
    {
        // Shopping from Tuesday on: Monday was cooked already, Tuesday eats its leftovers.
        var monday = Meal("a", "chili", "2026-12-07");
        var tuesday = Meal("b", "chili", "2026-12-08", leftovers: true);

        Assert.Empty(CookOnce.Cookings([tuesday], [monday, tuesday]));
    }

    [Fact]
    public void Cookings_LeftoversInTheNextWeek_AreBoughtWithSunday()
    {
        var sunday = Meal("a", "chili", "2026-12-13");
        var monday = Meal("b", "chili", "2026-12-14", leftovers: true);

        var cooking = Assert.Single(CookOnce.Cookings([sunday], [sunday, monday]));

        Assert.Equal("b", Assert.Single(cooking.Leftovers).Id);
    }

    [Fact]
    public void Cookings_UnmarkedRepeat_IsCookedTwice()
    {
        PlannedMeal[] plan = [Meal("a", "chili", "2026-12-07"), Meal("b", "chili", "2026-12-08")];

        Assert.All(CookOnce.Cookings(plan, plan), c => Assert.Empty(c.Leftovers));
        Assert.Equal(2, CookOnce.Cookings(plan, plan).Count);
    }
}
