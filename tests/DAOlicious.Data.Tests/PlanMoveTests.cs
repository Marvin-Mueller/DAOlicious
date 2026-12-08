using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Moving a planned dish to another day and meal (<see cref="MealPlan.Move"/>).</summary>
public sealed class PlanMoveTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static PlannedMeal Meal(string id, DateOnly day, MealSlot slot, string recipe = "gratin", string party = "alle", bool leftovers = false) =>
        new(id, day, slot, recipe, recipe, party, leftovers);

    [Fact]
    public void Move_ChangesDayAndMeal_KeepsPartyAndLeftoversMark()
    {
        IReadOnlyList<PlannedMeal> plan = [Meal("a", Monday, MealSlot.Dinner, party: "robin", leftovers: true), Meal("b", Monday, MealSlot.Lunch, "salat")];

        var move = MealPlan.Move(plan, "a", Monday.AddDays(2), MealSlot.Lunch);

        Assert.Equal(PlanMoveResult.Moved, move.Result);
        Assert.Equal(plan[0], move.Before);
        var moved = Assert.Single(move.Entries, e => e.Id == "a");
        Assert.Equal((Monday.AddDays(2), MealSlot.Lunch, "robin", true), (moved.Day, moved.Meal, moved.AudienceKey, moved.Leftovers));
        Assert.Equal(plan[1], Assert.Single(move.Entries, e => e.Id == "b"));
    }

    [Fact]
    public void Move_OntoTheSameDish_MergesIt_MovedPartyWins()
    {
        IReadOnlyList<PlannedMeal> plan = [Meal("a", Monday, MealSlot.Dinner, party: "robin"), Meal("b", Monday.AddDays(1), MealSlot.Dinner)];

        var move = MealPlan.Move(plan, "a", Monday.AddDays(1), MealSlot.Dinner);

        Assert.Equal(PlanMoveResult.Moved, move.Result);
        var kept = Assert.Single(move.Entries);
        Assert.Equal(("b", "robin"), (kept.Id, kept.AudienceKey));
    }

    [Fact]
    public void Move_OntoAFullDay_IsRefused_AndChangesNothing()
    {
        var target = Monday.AddDays(3);
        IReadOnlyList<PlannedMeal> plan =
        [
            Meal("a", Monday, MealSlot.Dinner),
            .. Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"f{i}", target, MealSlot.Lunch, $"r{i}")),
        ];

        var move = MealPlan.Move(plan, "a", target, MealSlot.Dinner);

        Assert.Equal(PlanMoveResult.Full, move.Result);
        Assert.Same(plan, move.Entries);
    }

    [Fact]
    public void Move_WithinItsOwnFullDay_IsAllowed()
    {
        IReadOnlyList<PlannedMeal> plan =
            [.. Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"f{i}", Monday, MealSlot.Lunch, $"r{i}"))];

        var move = MealPlan.Move(plan, "f0", Monday, MealSlot.Dinner);

        Assert.Equal(PlanMoveResult.Moved, move.Result);
        Assert.Equal(MealSlot.Dinner, move.Entries[0].Meal);
    }

    [Theory]
    [InlineData("gone", 2)]
    [InlineData("a", 7)]
    public void Move_UnknownEntryOrMeal_IsNotFound(string id, int meal)
    {
        IReadOnlyList<PlannedMeal> plan = [Meal("a", Monday, MealSlot.Dinner)];

        var move = MealPlan.Move(plan, id, Monday.AddDays(1), (MealSlot)meal);

        Assert.Equal(PlanMoveResult.NotFound, move.Result);
        Assert.Same(plan, move.Entries);
    }

    [Fact]
    public void Move_ToTheSameSlot_ChangesNothing()
    {
        IReadOnlyList<PlannedMeal> plan = [Meal("a", DateOnly.Parse("2026-12-09", CultureInfo.InvariantCulture), MealSlot.Dinner)];

        var move = MealPlan.Move(plan, "a", plan[0].Day, MealSlot.Dinner);

        Assert.Equal(PlanMoveResult.Moved, move.Result);
        Assert.Same(plan, move.Entries);
    }
}
