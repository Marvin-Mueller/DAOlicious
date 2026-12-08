using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Leftovers hint: same dish on consecutive days for a histamine-sensitive party.</summary>
public sealed class LeftoversTests
{
    private static PlannedMeal Meal(string id, string recipe, string day, MealSlot slot = MealSlot.Dinner, string party = "alle") =>
        new(id, DateOnly.Parse(day, CultureInfo.InvariantCulture), slot, recipe, recipe, party);

    private static bool Everyone(PlannedMeal _) => true;

    [Fact]
    public void SameDishNextDay_MarksBoth()
    {
        var roles = Leftovers.Roles([Meal("a", "chili", "2026-12-08"), Meal("b", "chili", "2026-12-09", MealSlot.Lunch)], Everyone);

        Assert.Equal(LeftoverRole.CookedAhead, roles["a"]);
        Assert.Equal(LeftoverRole.FromYesterday, roles["b"]);
    }

    [Fact]
    public void GapOrOtherDish_NoHint()
    {
        var roles = Leftovers.Roles(
        [
            Meal("a", "chili", "2026-12-08"),
            Meal("b", "chili", "2026-12-10"),
            Meal("c", "curry", "2026-12-11"),
            Meal("d", "curry", "2026-12-11", MealSlot.Lunch),
        ], Everyone);

        Assert.Empty(roles);
    }

    [Fact]
    public void LaterPartyNotSensitive_NoHint()
    {
        var roles = Leftovers.Roles(
            [Meal("a", "chili", "2026-12-08", party: "p1"), Meal("b", "chili", "2026-12-09", party: "p2")],
            m => m.AudienceKey == "p1");

        Assert.Empty(roles);
    }

    [Fact]
    public void RunOfThreeDays_MiddleIsFromYesterday()
    {
        var roles = Leftovers.Roles(
        [
            Meal("c", "soup", "2026-12-10"),
            Meal("a", "soup", "2026-12-08"),
            Meal("b", "soup", "2026-12-09"),
        ], Everyone);

        Assert.Equal(LeftoverRole.CookedAhead, roles["a"]);
        Assert.Equal(LeftoverRole.FromYesterday, roles["b"]);
        Assert.Equal(LeftoverRole.FromYesterday, roles["c"]);
    }

    [Fact]
    public void AcrossWeeks_SundayToMonday()
    {
        var roles = Leftovers.Roles([Meal("a", "stew", "2026-12-13"), Meal("b", "stew", "2026-12-14")], Everyone);

        Assert.Equal(2, roles.Count);
    }
}
