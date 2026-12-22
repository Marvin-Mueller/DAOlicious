using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core.Tests;

/// <summary>What the screens show while changes wait: the server's last answer with them on top.</summary>
public sealed class PendingChangesTests
{
    private static readonly DateOnly Monday = new(2026, 12, 21);

    private static ShoppingLine Line(string name, bool done = false) =>
        new(ShoppingList.KeyOf(name), name, "", [], [], NoSubstituteKnown: false, [], done);

    private static OutboxEntry[] Queue(params DeviceChange[] changes) => [.. changes.Select((c, i) => new OutboxEntry(i, false, c))];

    private static PlannedMeal Meal(string id, string recipe, string party = "alle") => new(id, Monday, MealSlot.Dinner, recipe, "Suppe", party);

    [Fact]
    public void TheLastTickPerLineWins()
    {
        var list = new AppShoppingListResponse("v1", null, [Line("Milch"), Line("Brot", done: true)]);

        var shown = PendingChanges.On(list, [new LineTicked("MILCH", true), new LineTicked("BROT", false), new LineTicked("MILCH", false), new LineTicked("WEG", true)]);

        Assert.All(shown.Lines, l => Assert.False(l.Done));
        Assert.Equal(2, shown.Lines.Count);
    }

    [Fact]
    public void AnOwnLineShowsAtOnceAndCanBeTicked()
    {
        var list = new AppShoppingListResponse("v1", null, [Line("Milch", done: true)]);

        var shown = PendingChanges.On(list, [new LineAdded("a", " Hafermilch ", null), new LineAdded("b", "milch", null), new LineTicked("HAFERMILCH", true)]);

        Assert.Equal([("Milch", false), ("Hafermilch", true)], shown.Lines.Select(l => (l.Name, l.Done)));
    }

    [Fact]
    public void AMealPlannedAgainOnlyChangesThePartyAndKeepsItsId()
    {
        var plan = new AppWeekPlanResponse(Monday, Monday.AddDays(7), [Meal("m1", "r1")]);
        var again = new MealPlanned("local-1", Monday, MealSlot.Dinner, "r1", "Suppe", "p-kim");

        Assert.Equal(("m1", "p-kim"), Assert.Single(PendingChanges.On(plan, [again]).Meals.Select(m => (m.Id, m.AudienceKey))));
        Assert.Empty(PendingChanges.On(plan, [again, new MealRemoved("local-1")]).Meals);
    }

    [Fact]
    public void AMovedMealShowsOnItsNewDay_AndLaterChangesFollowIt()
    {
        var plan = new AppWeekPlanResponse(Monday, Monday.AddDays(7), [Meal("m1", "r1")]);
        var move = new MealMoved("m1", Monday.AddDays(2), MealSlot.Lunch);

        var moved = Assert.Single(PendingChanges.On(plan, [move, new LeftoversSet("m1", true)]).Meals);

        Assert.Equal((Monday.AddDays(2), MealSlot.Lunch, true), (moved.Day, moved.Meal, moved.Leftovers));
        Assert.Empty(PendingChanges.On(plan, [move, new MealRemoved("m1")]).Meals);
        Assert.Equal(plan.Meals, PendingChanges.On(plan, [new MealMoved("weg", Monday, MealSlot.Lunch)]).Meals);
    }

    [Fact]
    public void AMealMovedOntoTheSameDishBecomesOne_WhichBothIdsMean()
    {
        var tuesday = Meal("m2", "r1") with { Day = Monday.AddDays(1) };
        var plan = new AppWeekPlanResponse(Monday, Monday.AddDays(7), [Meal("m1", "r1"), tuesday]);
        var move = new MealMoved("m1", tuesday.Day, tuesday.Meal);

        var merged = Assert.Single(PendingChanges.On(plan, [move]).Meals);

        Assert.Equal((tuesday.Id, tuesday.Day), (merged.Id, merged.Day));
        Assert.Empty(PendingChanges.On(plan, [move, new MealRemoved("m1")]).Meals);
        Assert.Equal(Monday.AddDays(3), Assert.Single(PendingChanges.On(plan, [move, new MealMoved("m1", Monday.AddDays(3), MealSlot.Dinner)]).Meals).Day);
    }

    [Fact]
    public void AMealStaysWhereItIsWhenTheOtherDayIsFull()
    {
        var full = Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"f{i}", $"f{i}") with { Day = Monday.AddDays(1) });
        var plan = new AppWeekPlanResponse(Monday, Monday.AddDays(7), [Meal("m1", "r1"), .. full]);

        Assert.Equal(Monday, PendingChanges.On(plan, [new MealMoved("m1", Monday.AddDays(1), MealSlot.Dinner)]).Meals.Single(m => m.Id == "m1").Day);
    }

    [Fact]
    public void PlannedMealsComeInTheOrderOfTheWeek()
    {
        var plan = new AppWeekPlanResponse(Monday, Monday.AddDays(7), [Meal("m1", "r1")]);

        var shown = PendingChanges.On(plan, [new MealPlanned("local-1", Monday, MealSlot.Lunch, "r2", "Salat", "alle"), new LeftoversSet("m1", true)]);

        Assert.Equal(["local-1", "m1"], shown.Meals.Select(m => m.Id));
        Assert.True(shown.Meals[1].Leftovers);
    }

    [Fact]
    public void LoggedEntriesShowOnceNewestFirst()
    {
        var noon = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        var meal = new DiaryAdded(new AppDiaryAdd("meal-0001", "p1", noon, DiaryKind.Meal, "r1"), "Suppe");
        var pain = new DiaryAdded(new AppDiaryAdd("pain-0001", "p1", noon.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2));
        var diary = new AppDiaryResponse([], [new DiaryEntry("a-meal-0001", "p1", noon, DiaryKind.Meal, "r1", "Suppe")]);

        var shown = PendingChanges.On(diary, [meal, pain]);

        Assert.Equal(["a-pain-0001", "a-meal-0001"], shown.Entries.Select(e => e.Id));
        Assert.Equal((Complaints.Headache, 2), (shown.Entries[0].Complaints, shown.Entries[0].Strength));
        Assert.Equal("a-pain-0001", Assert.Single(PendingChanges.On(diary, [meal, pain, new DiaryRemoved("a-meal-0001")]).Entries).Id);
    }

    [Fact]
    public void ABatchEndsBeforeAChangeThatNeedsTheOneBeforeItDone()
    {
        // The server adds lines before it ticks: in one request the new milk would come ticked.
        Assert.Equal(2, DeviceSync.Batch(Queue(new LineTicked("MILCH", true), new LineAdded("a", "Brot", null), new LineAdded("b", "Milch", null)), 100).Count);

        // Only the answer to the plan change says which id to remove.
        _ = Assert.Single(DeviceSync.Batch(Queue(new MealPlanned("local-1", Monday, MealSlot.Lunch, "r1", "Suppe", "alle"), new MealRemoved("local-1")), 100));
        Assert.Equal(2, DeviceSync.Batch(Queue(new MealRemoved("m1"), new LeftoversSet("m2", true)), 100).Count);
        // A move goes alone.
        var move = new MealMoved("m1", Monday, MealSlot.Lunch);
        _ = Assert.Single(DeviceSync.Batch(Queue(move, new MealRemoved("m2")), 100));
        _ = Assert.Single(DeviceSync.Batch(Queue(new LeftoversSet("m2", true), move), 100));

        // Sent again after a lost answer, the plan would find its meal empty and bring the dish back.
        var planned = new MealPlanned("local-1", Monday, MealSlot.Dinner, "r1", "Suppe", "alle");
        _ = Assert.Single(DeviceSync.Batch(Queue(planned, new MealRemoved("m1")), 100));
        _ = Assert.Single(DeviceSync.Batch(Queue(planned, move), 100));
        _ = Assert.Single(DeviceSync.Batch(Queue(new MealRemoved("m1"), new MealRemoved("m2")), 1));
    }
}
