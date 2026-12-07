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
}
