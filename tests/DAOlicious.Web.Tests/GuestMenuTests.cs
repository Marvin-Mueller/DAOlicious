using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Menu for everyone" (wish 21c): one starter, main and dessert that suit the whole table.</summary>
public sealed class GuestMenuTests
{
    private static readonly DateOnly Day = new(2026, 12, 12);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(string id, Verdict verdict, string main, params string[] tags) =>
        new(id, id, "manual", verdict, false, [], Tags: tags, MainIngredients: [main]);

    private static PlannedMeal Meal(string recipeId, MealSlot slot = MealSlot.Dinner) =>
        new("m-" + recipeId, Day, slot, recipeId, recipeId, "alle");

    private static List<(MenuCourse, string)> Ids(MenuSuggestion menu) =>
        [.. menu.Dishes.Select(m => (m.Course, m.Recipe.Id))];

    [Fact]
    public void OneDishPerCourse_GreenBeforeYellow_StarterBeforeSoup()
    {
        RecipeListItem[] list =
        [
            Recipe("soup", Verdict.Green, "kürbis", "suppe"),
            Recipe("starter-yellow", Verdict.Yellow, "rande", "vorspeise"),
            Recipe("starter", Verdict.Green, "fenchel", "vorspeise"),
            Recipe("main", Verdict.Yellow, "huhn", "hauptgericht"),
            Recipe("dessert", Verdict.Green, "apfel", "dessert"),
            Recipe("side", Verdict.Green, "reis", "beilage"),
        ];

        var menu = GuestMenu.Suggest(list, NoExtras, [], Day, MealSlot.Dinner);

        Assert.Equal([(MenuCourse.Starter, "starter"), (MenuCourse.Main, "main"), (MenuCourse.Dessert, "dessert")], Ids(menu));
    }

    [Fact]
    public void AdaptedBeforeUnchecked_InEveryCourse()
    {
        RecipeListItem[] list =
        [
            Recipe("main-unchecked", Verdict.Yellow, "huhn", "hauptgericht") with { Unchecked = ["Pfeffer"] },
            Recipe("main-adapted", Verdict.Yellow, "rind", "hauptgericht"),
        ];

        var menu = GuestMenu.Suggest(list, NoExtras, [], Day, MealSlot.Dinner);

        Assert.Equal([(MenuCourse.Main, "main-adapted")], Ids(menu));
    }

    [Fact]
    public void CoursesTheMealHas_AndDishesOfTheDay_AreSkipped()
    {
        RecipeListItem[] list =
        [
            Recipe("main", Verdict.Green, "huhn", "hauptgericht"),
            Recipe("lunch-dessert", Verdict.Green, "apfel", "dessert"),
            Recipe("starter", Verdict.Green, "fenchel", "vorspeise"),
        ];

        // Dinner already has a main dish; the only dessert is planned for lunch that day.
        var menu = GuestMenu.Suggest(list, NoExtras, [Meal("main"), Meal("lunch-dessert", MealSlot.Lunch)], Day, MealSlot.Dinner);

        Assert.Equal([(MenuCourse.Starter, "starter")], Ids(menu));
    }

    [Fact]
    public void Courses_AvoidTheSameMainIngredient_WhileSomethingElseIsLeft()
    {
        RecipeListItem[] list =
        [
            Recipe("apple-starter", Verdict.Green, "apfel", "vorspeise"),
            Recipe("main", Verdict.Green, "huhn", "hauptgericht"),
            Recipe("apple-dessert", Verdict.Green, "apfel", "dessert"),
            Recipe("pear-dessert", Verdict.Yellow, "birne", "dessert"),
        ];

        var menu = GuestMenu.Suggest(list, NoExtras, [], Day, MealSlot.Dinner);

        Assert.Equal("pear-dessert", menu.Dishes.Single(m => m.Course == MenuCourse.Dessert).Recipe.Id);
    }

    [Fact]
    public void OwnCategories_Count_AndNothingSuitable_LeavesTheCourseOpen()
    {
        RecipeListItem[] list = [Recipe("cake", Verdict.Green, "mehl")];
        var extras = new Dictionary<string, RecipeExtras> { ["cake"] = new("cake", Tags: ["dessert"]) };

        var menu = GuestMenu.Suggest(list, extras, [], Day, MealSlot.Dinner);

        Assert.Equal([(MenuCourse.Dessert, "cake")], Ids(menu));
        Assert.Empty(GuestMenu.Suggest([], NoExtras, [], Day, MealSlot.Dinner).Dishes);
    }

    [Fact]
    public void SameInput_SameMenu()
    {
        RecipeListItem[] list = [.. Enumerable.Range(1, 9).Select(i => Recipe($"main-{i}", Verdict.Green, $"m{i}", "hauptgericht"))];

        Assert.Equal(
            Ids(GuestMenu.Suggest(list, NoExtras, [], Day, MealSlot.Dinner)),
            Ids(GuestMenu.Suggest([.. list.Reverse()], NoExtras, [], Day, MealSlot.Dinner)));
    }

    [Fact]
    public void APlannedDishThatIsRedForTheTable_StillFillsItsCourse_ButRedIsNeverSuggested()
    {
        RecipeListItem[] list =
        [
            Recipe("red-main", Verdict.Red, "tomate", "hauptgericht"),
            Recipe("main", Verdict.Green, "huhn", "hauptgericht"),
            Recipe("red-dessert", Verdict.Red, "schokolade", "dessert"),
        ];

        var menu = GuestMenu.Suggest(list, NoExtras, [Meal("red-main")], Day, MealSlot.Dinner);

        Assert.Empty(menu.Dishes);
        Assert.Equal(2, menu.OpenCourses);
    }

    [Fact]
    public void OpenCourses_IsZero_WhenTheMealHasEveryCourse_WhateverItsVerdicts()
    {
        RecipeListItem[] list =
        [
            Recipe("soup", Verdict.Green, "kürbis", "suppe"),
            Recipe("main", Verdict.Yellow, "huhn", "hauptgericht"),
            Recipe("dessert", Verdict.Red, "schokolade", "dessert"),
        ];
        PlannedMeal[] plan = [Meal("soup"), Meal("main"), Meal("dessert")];

        Assert.Equal(0, GuestMenu.Suggest(list, NoExtras, plan, Day, MealSlot.Dinner).OpenCourses);
        Assert.Equal(3, GuestMenu.Suggest(list, NoExtras, plan, Day, MealSlot.Lunch).OpenCourses);
    }
}
