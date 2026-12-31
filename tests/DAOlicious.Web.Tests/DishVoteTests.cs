using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The vote on tonight's dish (docs/features/dish-vote.md): candidates, counting and the store.</summary>
public sealed class DishVoteTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 17, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];
    private readonly TestDataDir _dir = new("dao-vote-");

    public void Dispose() => _dir.Dispose();

    private static RecipeListItem Recipe(string id, Verdict verdict = Verdict.Green, string[]? mains = null, params string[] tags) =>
        new(id, id, "manual", verdict, false, [], Tags: tags.Length == 0 ? ["hauptgericht"] : tags, MainIngredients: mains);

    private static PlannedMeal Meal(DateOnly day, string recipeId, MealSlot slot = MealSlot.Dinner) =>
        new(recipeId + day.DayNumber, day, slot, recipeId, recipeId, "alle");

    private static DishVote Vote(params (string Person, string Recipe)[] ballots) =>
        new("v", Today, MealSlot.Dinner, "alle", ["a", "b", "c"], ballots.ToDictionary(b => b.Person, b => b.Recipe), null, Now);

    [Fact]
    public void Suggest_GreenFirst_YellowOnlyFillsUp_NeverRed()
    {
        RecipeListItem[] recipes = [Recipe("y1", Verdict.Yellow), Recipe("r1", Verdict.Red), Recipe("g1"), Recipe("g2")];

        var ids = VoteSuggest.For(recipes, NoExtras, [], Today).Select(r => r.Id).ToList();

        Assert.Equal(3, ids.Count);
        Assert.Equal(["g1", "g2"], ids.Take(2).Order());
        Assert.Equal("y1", ids[2]);
    }

    [Fact]
    public void Suggest_AdaptedBeforeUnchecked()
    {
        RecipeListItem[] recipes =
        [
            Recipe("u1", Verdict.Yellow) with { Unchecked = ["Pfeffer"] },
            Recipe("u2", Verdict.Yellow) with { Unchecked = ["Zimt"] },
            Recipe("y1", Verdict.Yellow),
            Recipe("g1"),
        ];

        var ids = VoteSuggest.For(recipes, NoExtras, [], Today).Select(r => r.Id).ToList();

        Assert.Equal(3, ids.Count);
        Assert.Equal(["g1", "y1"], ids.Take(2));
        Assert.StartsWith("u", ids[2], StringComparison.Ordinal);
    }

    [Fact]
    public void Suggest_ThreeGreenLeaveYellowOut()
    {
        RecipeListItem[] recipes = [Recipe("y1", Verdict.Yellow), Recipe("g1"), Recipe("g2"), Recipe("g3"), Recipe("g4")];

        var ids = VoteSuggest.For(recipes, NoExtras, [], Today).Select(r => r.Id).ToList();

        Assert.Equal(3, ids.Count);
        Assert.DoesNotContain("y1", ids);
    }

    [Fact]
    public void Suggest_SkipsRecipesPlannedAWeekAroundAndSidesOrDesserts()
    {
        RecipeListItem[] recipes = [Recipe("a"), Recipe("b"), Recipe("c"), Recipe("cake", tags: "dessert")];
        PlannedMeal[] plan = [Meal(Today.AddDays(-6), "a"), Meal(Today.AddDays(5), "b", MealSlot.Lunch)];

        Assert.Empty(VoteSuggest.For(recipes, NoExtras, plan, Today));
    }

    [Fact]
    public void Suggest_FewerThanTwoGiveNone()
    {
        Assert.Empty(VoteSuggest.For([Recipe("g1"), Recipe("r", Verdict.Red)], NoExtras, [], Today));
    }

    [Fact]
    public void Suggest_PrefersVariedMainIngredients_AgainstNeighboursAndEachOther()
    {
        RecipeListItem[] recipes =
        [
            Recipe("chicken-1", mains: ["Huhn"]),
            Recipe("chicken-2", mains: ["huhn"]),
            Recipe("beef", mains: ["Rind"]),
            Recipe("fish", mains: ["Lachs"]),
            Recipe("lunch", mains: ["Lachs"]),
        ];
        // Salmon for lunch today: fish comes last, only to fill up.
        PlannedMeal[] plan = [Meal(Today.AddDays(-30), "lunch"), Meal(Today, "lunch", MealSlot.Lunch)];
        recipes = [.. recipes.Where(r => r.Id != "lunch")];

        var ids = VoteSuggest.For(recipes, NoExtras, plan, Today, [Recipe("lunch", mains: ["Lachs"])]).Select(r => r.Id).ToList();

        Assert.Equal(3, ids.Count);
        Assert.Contains("beef", ids.Take(2));
        _ = Assert.Single(ids.Take(2), id => id.StartsWith("chicken", StringComparison.Ordinal));
    }

    [Fact]
    public void Suggest_IsStableWithinADay()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(1, 9).Select(i => Recipe($"g{i}"))];

        Assert.Equal(
            VoteSuggest.For(recipes, NoExtras, [], Today).Select(r => r.Id),
            VoteSuggest.For([.. recipes.Reverse()], NoExtras, [], Today).Select(r => r.Id));
    }

    [Fact]
    public void Winner_MostBallots()
    {
        var outcome = VoteCount.Winner(Vote(("p1", "b"), ("p2", "b"), ("p3", "a")), ["p1", "p2", "p3"], _ => Verdict.Green);

        Assert.Equal(new VoteOutcome("b", 2, false, 3), outcome);
    }

    [Fact]
    public void Winner_TieGoesToGreenBeforeYellow_ThenOrder()
    {
        static Verdict? Colour(string id)
        {
            return id == "a" ? Verdict.Yellow : Verdict.Green;
        }

        Assert.Equal(new VoteOutcome("c", 1, true, 2), VoteCount.Winner(Vote(("p1", "a"), ("p2", "c")), ["p1", "p2"], Colour));
        Assert.Equal(new VoteOutcome("b", 1, true, 2), VoteCount.Winner(Vote(("p1", "c"), ("p2", "b")), ["p1", "p2"], Colour));
    }

    [Fact]
    public void Winner_RedOrGoneCannotWin_AndOutsidersDoNotCount()
    {
        static Verdict? Colour(string id)
        {
            return id switch { "a" => Verdict.Red, "b" => null, _ => Verdict.Yellow };
        }

        var outcome = VoteCount.Winner(Vote(("p1", "a"), ("p2", "a"), ("p3", "b"), ("p4", "c"), ("guest", "a")), ["p1", "p2", "p3", "p4"], Colour);

        Assert.Equal(new VoteOutcome("c", 1, false, 4), outcome);
    }

    [Fact]
    public void Winner_NoBallotsNoWinner()
    {
        Assert.Null(VoteCount.Winner(Vote(), ["p1"], _ => Verdict.Green));
        Assert.Null(VoteCount.Winner(Vote(("p1", "a")), ["p1"], _ => Verdict.Red));
    }

    [Fact]
    public void IsComplete_WhenEveryoneOfThePartyVoted()
    {
        Assert.False(VoteCount.IsComplete(Vote(("p1", "a")), ["p1", "p2"]));
        Assert.True(VoteCount.IsComplete(Vote(("p1", "a"), ("p2", "a")), ["p1", "p2"]));
    }

    [Fact]
    public void Store_RoundTrip_CastEnd()
    {
        var store = new DishVoteStore(new HouseholdFolder(_dir));
        var vote = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b"], null, Now, Today);

        Assert.Equal(vote.Id, store.Start(Today, MealSlot.Dinner, "x", ["c", "d"], null, Now, Today).Id);
        Assert.Null(store.Cast(vote.Id, "p1", "c", Today));
        Assert.Equal("a", store.Cast(vote.Id, "p1", "a", Today)!.Ballots["p1"]);
        Assert.Equal("b", store.Cast(vote.Id, "p1", "b", Today)!.Ballots["p1"]);

        var reread = new DishVoteStore(new HouseholdFolder(_dir)).Find(Today, MealSlot.Dinner, Today)!;
        Assert.Equal(["a", "b"], reread.Candidates);
        Assert.Equal("b", reread.Ballots["p1"]);

        // A settlement that keeps the vote open changes nothing.
        Assert.Null(store.End(vote.Id, _ => new VoteSettlement(false, null), Now, Today));
        Assert.True(store.Find(Today, MealSlot.Dinner, Today)!.IsOpen);

        var outcome = new VoteOutcome("b", 1, false, 1);
        Assert.NotNull(store.End(vote.Id, current => new VoteSettlement(true, current.Ballots["p1"] == "b" ? outcome : null), Now, Today));
        Assert.Null(store.End(vote.Id, _ => new VoteSettlement(true, null), Now, Today));
        Assert.Null(store.Cast(vote.Id, "p2", "a", Today));
        var ended = store.Find(Today, MealSlot.Dinner, Today)!;
        Assert.False(ended.IsOpen);
        Assert.Equal("b", ended.Winner);
        Assert.Equal(outcome, ended.Outcome);

        // An ended vote is replaced by a new one (its dish was taken off the plan again).
        var again = store.Start(Today, MealSlot.Dinner, "alle", ["c", "d"], null, Now, Today);
        Assert.NotEqual(vote.Id, again.Id);
    }

    [Fact]
    public void Store_End_CanPlanInsideTheLock_AndEndWithoutADish()
    {
        var folder = new HouseholdFolder(_dir);
        var store = new DishVoteStore(folder);
        var plan = new MealPlanStore(folder);
        var vote = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b"], null, Now, Today);

        // The settlement runs inside the household lock and may write the plan (same lock, re-entered).
        var ended = store.End(vote.Id, current => new VoteSettlement(plan.Add(current.Day, current.Meal, "a", "A", current.PartyKey, Today), null), Now, Today);

        Assert.NotNull(ended);
        Assert.Null(ended.Winner);
        Assert.Null(ended.Outcome);
        _ = Assert.Single(plan.GetAll());
    }

    [Fact]
    public void CanWin_OnlyGreenAndYellow()
    {
        Assert.True(VoteCount.CanWin(Verdict.Green));
        Assert.True(VoteCount.CanWin(Verdict.Yellow));
        Assert.False(VoteCount.CanWin(Verdict.Red));
        Assert.False(VoteCount.CanWin(null));
    }

    [Fact]
    public void Store_APastVoteIsOver_ButStaysForTheTaste_AsLongAsThePlan()
    {
        var store = new DishVoteStore(new HouseholdFolder(_dir));
        _ = store.Start(Today, MealSlot.Dinner, "alle", ["a", "b"], null, Now, Today);

        var id = store.Find(Today, MealSlot.Dinner, Today)!.Id;
        _ = store.Cast(id, "p1", "a", Today);
        var tomorrow = Today.AddDays(1);

        Assert.Empty(store.Past(Today));
        Assert.Null(store.Find(Today, MealSlot.Dinner, tomorrow));
        Assert.Null(store.Cast(id, "p1", "b", tomorrow));
        Assert.Equal("a", Assert.Single(store.Past(tomorrow)).Ballots["p1"]);

        var later = Today.AddDays(MealPlanStore.KeepDays + 1);
        _ = store.Start(later, MealSlot.Dinner, "alle", ["c", "d"], null, Now, later);
        Assert.Empty(store.Past(later));
        Assert.DoesNotContain("\"2026-12-09\"", File.ReadAllText(store.FilePath), StringComparison.Ordinal);
    }
}
