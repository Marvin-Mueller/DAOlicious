using DAOlicious.Data;

namespace DAOlicious.App.Core.Tests;

/// <summary>Removing a meal takes back everything waiting that would show or plan it again.</summary>
public sealed class MealUndoTests
{
    private static readonly DateOnly Monday = new(2026, 12, 21);
    private static readonly PlannedMeal OnServer = new("m1", Monday, MealSlot.Dinner, "r1", "Suppe", "alle");

    private static MealPlanned Plan(string id, string recipe = "r1") => new(id, Monday, MealSlot.Dinner, recipe, "Suppe", "alle");

    private static OutboxEntry[] Queue(int sent, params DeviceChange[] changes) => [.. changes.Select((c, i) => new OutboxEntry(i, i < sent, c))];

    private static (long[] Dropped, string? Removed) Undo(string mealId, PlannedMeal[] stored, OutboxEntry[] waiting)
    {
        var undo = MealUndo.Of(mealId, stored, waiting);
        return ([.. undo.Dropped.Select(e => e.Seq)], undo.Removal?.MealId);
    }

    [Fact]
    public void EveryUnsentPlanOfTheDishDisappearsWithItsLeftoversMark()
    {
        var (dropped, removed) = Undo("local-1", [], Queue(0, Plan("local-1"), Plan("local-2"), Plan("local-3", "r2"), new LeftoversSet("local-2", true)));

        Assert.Equal([0, 1, 3], dropped);
        Assert.Null(removed);
    }

    [Fact]
    public void AfterASentPlanTheRemovalWaitsInLine()
    {
        var (dropped, removed) = Undo("local-1", [], Queue(1, Plan("local-1"), Plan("local-2")));

        Assert.Equal([1], dropped);
        Assert.Equal("local-1", removed);
    }

    [Theory]
    [InlineData("m1")]
    [InlineData("local-1")]
    public void AMealTheServerHasIsRemovedThereUnderItsOwnId(string shownAs)
    {
        var (dropped, removed) = Undo(shownAs, [OnServer], Queue(0, Plan("local-1")));

        Assert.Equal([0], dropped);
        Assert.Equal("m1", removed);
    }

    [Theory]
    [InlineData("m1")]
    [InlineData("local-2")]
    public void AfterASentPlanTheRemovalWaitsForItsAnswerEvenWhenTheServerHadTheMeal(string shownAs)
    {
        var (dropped, removed) = Undo(shownAs, [OnServer], Queue(2, Plan("local-1"), Plan("local-2")));

        Assert.Empty(dropped);
        Assert.Equal("local-2", removed);
    }

    [Fact]
    public void AnEarlierRemovalStaysAndIsNotRepeated()
    {
        var (dropped, removed) = Undo("local-1", [OnServer], Queue(0, new MealRemoved("m1"), Plan("local-1")));

        Assert.Equal([1], dropped);
        Assert.Null(removed);
    }

    [Fact]
    public void AMealTheDeviceNoLongerKnowsIsStillRemovedOnTheServer()
    {
        var (dropped, removed) = Undo("m9", [OnServer], Queue(0, Plan("local-1")));

        Assert.Empty(dropped);
        Assert.Equal("m9", removed);
    }
}
