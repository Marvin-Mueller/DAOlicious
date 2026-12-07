using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Fill the week": which evenings are open and which recipes they get.</summary>
public sealed class WeekFillTests
{
    /// <summary>A Wednesday: Monday and Tuesday of this week are past.</summary>
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(string id, Verdict verdict = Verdict.Green, params string[] tags) =>
        new(id, id, "manual", verdict, false, [], Tags: tags);

    private static PlannedMeal Meal(DateOnly day, string recipeId, MealSlot slot = MealSlot.Dinner) =>
        new(recipeId + day.DayNumber, day, slot, recipeId, recipeId, "alle");

    [Fact]
    public void OpenEvenings_AreTodayAndLater_WithoutDinner()
    {
        PlannedMeal[] plan = [Meal(Today.AddDays(1), "x"), Meal(Today.AddDays(2), "y", MealSlot.Lunch)];

        var open = WeekFill.OpenEvenings(plan, Monday, Today);

        // Wed, (Thu has dinner), Fri (only lunch), Sat, Sun.
        Assert.Equal([Today, Today.AddDays(2), Today.AddDays(3), Today.AddDays(4)], open);
    }

    [Fact]
    public void Suggest_OnlyGreenDinners_MainDishesFirst()
    {
        RecipeListItem[] recipes =
        [
            Recipe("soup", Verdict.Green, "suppe"),
            Recipe("yellow-main", Verdict.Yellow, "hauptgericht"),
            Recipe("side", Verdict.Green, "beilage"),
            Recipe("cake", Verdict.Green, "dessert"),
            Recipe("main", Verdict.Green, "Hauptgericht"),
            Recipe("untagged"),
        ];

        var picks = WeekFill.Suggest(recipes, NoExtras, [], Monday, Today).Select(p => p.Recipe.Id).ToList();

        // Five open evenings, but only three green recipes that make a dinner.
        Assert.Equal(["main", "untagged", "soup"], picks);
    }

    [Fact]
    public void Suggest_SkipsRecipesPlannedThisOrLastWeek()
    {
        RecipeListItem[] recipes = [Recipe("a", tags: "hauptgericht"), Recipe("b", tags: "hauptgericht"), Recipe("c", tags: "hauptgericht")];
        PlannedMeal[] plan = [Meal(Monday.AddDays(-3), "a"), Meal(Monday, "b", MealSlot.Lunch)];

        var picks = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today);

        Assert.Equal("c", Assert.Single(picks).Recipe.Id);
    }

    [Fact]
    public void Suggest_UsesTheHouseholdsOwnCategory()
    {
        RecipeListItem[] recipes = [Recipe("gratin", tags: "beilage")];
        var extras = new Dictionary<string, RecipeExtras> { ["gratin"] = new("gratin", Tags: ["hauptgericht"]) };

        _ = Assert.Single(WeekFill.Suggest(recipes, extras, [], Monday, Today));
    }

    [Fact]
    public void Suggest_IsStableForAWeek_AndVariesBetweenWeeks()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 30).Select(i => Recipe($"r{i}", tags: "hauptgericht"))];

        string[] Picks(DateOnly week)
        {
            return [.. WeekFill.Suggest(recipes, NoExtras, [], week, week).Select(p => p.Recipe.Id)];
        }

        Assert.Equal(Picks(Monday), Picks(Monday));
        Assert.Equal(7, Picks(Monday).Distinct().Count());
        Assert.NotEqual(Picks(Monday), Picks(Monday.AddDays(7)));
    }

    private static RecipeListItem Dish(string id, string main, params string[] tags) =>
        new(id, id, "manual", Verdict.Green, false, [], Tags: tags, MainIngredients: [main]);

    [Fact]
    public void Suggest_NoMainIngredientOnTwoEveningsInARow()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 14).Select(i => Dish($"r{i}", i % 2 == 0 ? "huhn" : "lachs", "hauptgericht"))];

        foreach (var week in new[] { Monday, Monday.AddDays(7), Monday.AddDays(14) })
        {
            var picks = WeekFill.Suggest(recipes, NoExtras, [], week, week);

            Assert.Equal(7, picks.Count);
            Assert.All(picks.Zip(picks.Skip(1)), pair =>
                Assert.NotEqual(pair.First.Recipe.MainIngredients, pair.Second.Recipe.MainIngredients));
        }
    }

    [Fact]
    public void Suggest_LooksAtMealsPlannedTheDayBeforeAndAfter()
    {
        RecipeListItem[] recipes =
        [
            Dish("planned-chicken", "huhn", "hauptgericht"),
            Dish("planned-salmon", "lachs", "hauptgericht"),
            Dish("chicken", "huhn", "hauptgericht"),
            Dish("salmon", "Lachs", "hauptgericht"),
            Dish("tofu", "tofu"),
        ];
        // Tuesday (past) chicken, Thursday salmon; Wednesday is the only open evening before Friday.
        PlannedMeal[] plan = [Meal(Today.AddDays(-1), "planned-chicken"), Meal(Today.AddDays(1), "planned-salmon")];

        var picks = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today);

        // Wednesday skips both main dishes for the untagged tofu dish; Friday may have chicken
        // again (salmon was on Thursday), Saturday then takes salmon.
        Assert.Equal(["tofu", "chicken", "salmon"], picks.Select(p => p.Recipe.Id));
    }

    [Fact]
    public void Suggest_RepeatsAMainIngredient_RatherThanLeaveAnEveningEmpty()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 5).Select(i => Dish($"r{i}", "huhn", "hauptgericht"))];

        Assert.Equal(5, WeekFill.Suggest(recipes, NoExtras, [], Monday, Today).Count);
    }

    [Fact]
    public void Suggest_CountsPlannedNeighboursOutsideTheCandidates()
    {
        // Thursday's chicken is planned for another party and red for this one: not a candidate,
        // but its main ingredient still keeps chicken off Wednesday and Friday.
        RecipeListItem[] recipes =
        [
            Dish("chicken-1", "huhn", "hauptgericht"),
            Dish("chicken-2", "huhn", "hauptgericht"),
            Dish("salmon", "lachs", "hauptgericht"),
            Dish("beef", "rind", "hauptgericht"),
        ];
        RecipeListItem[] planned = [Dish("planned-chicken", "huhn", "hauptgericht") with { Verdict = Verdict.Red }];
        PlannedMeal[] plan = [Meal(Today.AddDays(1), "planned-chicken")];

        var picks = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today, planned);

        Assert.DoesNotContain(picks, p => p.Day == Today && p.Recipe.Id.StartsWith("chicken", StringComparison.Ordinal));
        Assert.DoesNotContain(picks, p => p.Day == Today.AddDays(2) && p.Recipe.Id.StartsWith("chicken", StringComparison.Ordinal));
    }

    [Fact]
    public void Suggest_VarietyNeverSwapsAMainDishForASoupOrAnUnknownDish()
    {
        RecipeListItem[] recipes =
        [
            Dish("chicken", "huhn", "hauptgericht"),
            Dish("soup", "kürbis", "suppe"),
            Recipe("unknown"),
        ];
        PlannedMeal[] plan = [Meal(Today.AddDays(-1), "chicken-before")];
        RecipeListItem[] planned = [Dish("chicken-before", "huhn", "hauptgericht")];

        var picks = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today, planned);

        Assert.Equal("chicken", picks[0].Recipe.Id);
    }

    [Fact]
    public void Suggest_PrefersAVariedMainDish_WithinTheBestCategory()
    {
        RecipeListItem[] recipes =
        [
            Dish("chicken", "huhn", "hauptgericht"),
            Dish("salmon", "lachs", "hauptgericht"),
            Dish("tofu", "tofu"),
        ];
        PlannedMeal[] plan = [Meal(Today.AddDays(-1), "chicken-before")];
        RecipeListItem[] planned = [Dish("chicken-before", "huhn", "hauptgericht")];

        var picks = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today, planned);

        Assert.Equal("salmon", picks[0].Recipe.Id);
    }
}
