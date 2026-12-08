using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Meal prep (docs/features/meal-prep.md): later meals and freezer portions eat from one batch.</summary>
public sealed class MealPrepTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    /// <summary>End of the planning horizon (today plus four weeks).</summary>
    private static readonly DateOnly LastDay = Today.AddDays(28);

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);

    private static PlannedMeal Meal(string id, string recipe, string day, string? cookedIn = null, bool leftovers = false, MealSlot slot = MealSlot.Dinner, int freezer = 0) =>
        new(id, Day(day), slot, recipe, recipe, "alle", leftovers, cookedIn, freezer);

    private static int _ids;

    private static IEnumerable<PlannedMeal> FullDay(string day) =>
        Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"x{day}{i}", $"dish{i}", day));

    private static string NewId() => $"new{Interlocked.Increment(ref _ids)}";

    [Fact]
    public void CookedIn_ExplicitLinkReachesAnyEarlierDay()
    {
        var cookedIn = CookOnce.CookedIn([Meal("a", "chili", "2026-12-07"), Meal("b", "chili", "2026-12-10", cookedIn: "a")]);

        Assert.Equal("a", cookedIn["b"].Id);
    }

    [Fact]
    public void CookedIn_ExplicitLinkWinsOverTheLeftoversMark()
    {
        var cookedIn = CookOnce.CookedIn(
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-08"),
            Meal("c", "chili", "2026-12-09", cookedIn: "a", leftovers: true),
        ]);

        Assert.Equal("a", cookedIn["c"].Id);
        Assert.False(cookedIn.ContainsKey("b"));
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("later")]
    [InlineData("other")]
    public void CookedIn_StaleLink_CountsAsNormalMeal(string target)
    {
        // Removed meal, a later meal, or another dish: the meal is cooked itself.
        var cookedIn = CookOnce.CookedIn(
        [
            Meal("b", "chili", "2026-12-08", cookedIn: target),
            Meal("later", "chili", "2026-12-09"),
            Meal("other", "curry", "2026-12-07"),
        ]);

        Assert.False(cookedIn.ContainsKey("b"));
    }

    [Fact]
    public void CookedIn_ChainLeadsBackToTheBatch()
    {
        var cookedIn = CookOnce.CookedIn(
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-08", leftovers: true),
            Meal("c", "chili", "2026-12-11", cookedIn: "b"),
        ]);

        Assert.Equal("a", cookedIn["c"].Id);
    }

    [Fact]
    public void Cookings_FreezerPortionsMakeABatch()
    {
        PlannedMeal[] plan = [Meal("a", "chili", "2026-12-07", freezer: 2), Meal("b", "curry", "2026-12-07")];

        var cookings = CookOnce.Cookings(plan, plan);

        Assert.True(cookings[0].IsBatch);
        Assert.False(cookings[1].IsBatch);
    }

    [Fact]
    public void Days_OffersTheNextSevenDays_TickedWithTheDish_FullWithoutIt()
    {
        var batch = Meal("a", "chili", "2026-12-07");
        PlannedMeal[] plan = [batch, Meal("b", "chili", "2026-12-09"), .. FullDay("2026-12-10")];

        var days = MealPrep.Days(batch, plan, LastDay);

        Assert.Equal(MealPrep.DaysAhead, days.Count);
        Assert.Equal(Day("2026-12-08"), days[0].Day);
        Assert.Equal([Day("2026-12-09")], days.Where(d => d.Ticked).Select(d => d.Day));
        Assert.Equal([Day("2026-12-10")], days.Where(d => d.Full).Select(d => d.Day));
    }

    [Fact]
    public void Save_LinksExistingDays_PlansNewOnes_AndKeepsFreezerPortions()
    {
        PlannedMeal[] plan = [Meal("a", "chili", "2026-12-07"), Meal("b", "chili", "2026-12-08", slot: MealSlot.Lunch)];

        var saved = MealPrep.Save(plan, "a", [Day("2026-12-08"), Day("2026-12-11")], 3, Today, LastDay, NewId);

        Assert.Equal(3, saved.Single(m => m.Id == "a").FreezerPortions);
        Assert.Equal("a", saved.Single(m => m.Id == "b").CookedIn);
        var added = Assert.Single(saved, m => m.Day == Day("2026-12-11"));
        Assert.Equal(("chili", MealSlot.Dinner, "alle", "a"), (added.RecipeId, added.Meal, added.AudienceKey, added.CookedIn));
    }

    [Fact]
    public void Save_UntickedDayCooksFreshAgain_MealStays()
    {
        PlannedMeal[] plan =
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-08", leftovers: true),
            Meal("c", "chili", "2026-12-10", cookedIn: "a"),
        ];

        var saved = MealPrep.Save(plan, "a", [Day("2026-12-10")], 0, Today, LastDay, NewId);

        Assert.Equal(3, saved.Count);
        var b = saved.Single(m => m.Id == "b");
        Assert.False(b.Leftovers);
        Assert.Null(b.CookedIn);
        Assert.Equal("a", saved.Single(m => m.Id == "c").CookedIn);
    }

    [Fact]
    public void Save_IgnoresDaysOutOfRange_FullDays_AndClampsFreezer()
    {
        PlannedMeal[] plan = [Meal("a", "chili", "2026-12-07"), .. FullDay("2026-12-08")];

        var saved = MealPrep.Save(plan, "a", [Day("2026-12-07"), Day("2026-12-08"), Day("2026-12-20")], 99, Today, LastDay, NewId);

        Assert.Equal(plan.Length, saved.Count);
        Assert.Equal(MealPrep.MaxFreezerPortions, saved.Single(m => m.Id == "a").FreezerPortions);
    }

    [Fact]
    public void Save_PastOrLinkedBatch_ChangesNothing()
    {
        PlannedMeal[] plan = [Meal("p", "chili", "2026-12-06"), Meal("a", "chili", "2026-12-07", cookedIn: "p")];

        // Always a new list (the store clears its own list before adding the result back).
        foreach (var saved in new[]
        {
            MealPrep.Save(plan, "p", [Day("2026-12-09")], 2, Today, LastDay, NewId),
            MealPrep.Save(plan, "a", [Day("2026-12-09")], 2, new DateOnly(2026, 12, 5), LastDay, NewId),
            MealPrep.Save(plan, "unknown", [], 2, Today, LastDay, NewId),
        })
        {
            Assert.NotSame(plan, saved);
            Assert.Equal(plan, saved);
        }
    }

    [Fact]
    public void Days_BlockTheDishOfAnotherBatch_AndSaveLeavesItThere()
    {
        PlannedMeal[] plan =
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("b", "chili", "2026-12-09", freezer: 2),
            Meal("c", "chili", "2026-12-10", cookedIn: "b"),
            Meal("d", "chili", "2026-12-11"),
        ];

        var days = MealPrep.Days(plan[0], plan, LastDay);

        Assert.Equal([Day("2026-12-09"), Day("2026-12-10")], days.Where(d => d.OtherBatch).Select(d => d.Day));
        Assert.Equal([Day("2026-12-11")], days.Where(d => d.Ticked).Select(d => d.Day));
        Assert.All(days.Where(d => d.OtherBatch), d => Assert.False(d.Open));

        var saved = MealPrep.Save(plan, "a", [Day("2026-12-09"), Day("2026-12-10"), Day("2026-12-11")], 0, Today, LastDay, NewId);

        Assert.Equal(plan.Length, saved.Count);
        Assert.Null(saved.Single(m => m.Id == "b").CookedIn);
        Assert.Equal(2, saved.Single(m => m.Id == "b").FreezerPortions);
        Assert.Equal("b", saved.Single(m => m.Id == "c").CookedIn);
        Assert.Equal("a", saved.Single(m => m.Id == "d").CookedIn);
    }

    [Fact]
    public void DaysAndSave_StayWithinTheOfferedRange_AndThePlanningHorizon()
    {
        PlannedMeal[] plan =
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("far", "chili", "2026-12-20", cookedIn: "a"),
        ];
        var lastDay = Day("2026-12-10");

        Assert.Equal(3, MealPrep.Days(plan[0], plan, lastDay).Count);

        var saved = MealPrep.Save(plan, "a", [Day("2026-12-11")], 0, Today, lastDay, NewId);

        Assert.Equal("a", saved.Single(m => m.Id == "far").CookedIn);
        Assert.DoesNotContain(saved, m => m.Day == Day("2026-12-11"));
    }

    [Fact]
    public void Roles_StaleFreezerPortionsOnALinkedMeal_DoNotMakeItABatch()
    {
        PlannedMeal[] plan = [Meal("a", "fish", "2026-12-07"), Meal("b", "fish", "2026-12-10", cookedIn: "a", freezer: 3)];

        var roles = Leftovers.Roles(plan, _ => true);

        Assert.Equal(LeftoverRole.FromBatch, roles["b"]);
        Assert.Equal(LeftoverRole.CookedForLater, roles["a"]);
    }

    [Fact]
    public void CookFresh_ClearsLinkAndMark()
    {
        var fresh = MealPrep.CookFresh(Meal("b", "chili", "2026-12-08", cookedIn: "a", leftovers: true));

        Assert.False(fresh.Leftovers);
        Assert.Null(fresh.CookedIn);
    }

    [Fact]
    public void LeftoverRoles_BatchForLaterDays_AndFreezer()
    {
        var roles = Leftovers.Roles(
        [
            Meal("a", "chili", "2026-12-07"),
            Meal("c", "chili", "2026-12-10", cookedIn: "a"),
            Meal("f", "curry", "2026-12-07", freezer: 2),
            Meal("g", "soup", "2026-12-07", freezer: 2),
        ], m => m.Id != "g");

        Assert.Equal(LeftoverRole.CookedForLater, roles["a"]);
        Assert.Equal(LeftoverRole.FromBatch, roles["c"]);
        Assert.Equal(LeftoverRole.CookedForLater, roles["f"]);
        Assert.False(roles.ContainsKey("g"));
        Assert.True(LeftoverRole.FromBatch.EatsEarlierCooking());
        Assert.False(LeftoverRole.CookedForLater.EatsEarlierCooking());
    }
}
