using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The menu of an evening looked at again after an answer (docs/plans/evening.md, "The menu stays right").</summary>
public sealed class EveningMenuTests
{
    private static readonly DateOnly Day = new(2027, 1, 9);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(string id, Verdict verdict, string main, params string[] tags) =>
        new(id, id, "manual", verdict, false, [], Tags: tags, MainIngredients: [main]);

    private static PlannedMeal Meal(string recipeId, DateOnly? day = null) =>
        new("m-" + recipeId, day ?? Day, MealSlot.Dinner, recipeId, recipeId, "alle");

    private static List<string> Pairs(IReadOnlyList<MenuExchange> exchanges) =>
        [.. exchanges.Select(x => $"{x.Goes.RecipeId}>{x.Comes.Id}")];

    private static readonly RecipeListItem[] List =
    [
        Recipe("soup", Verdict.Green, "kürbis", "vorspeise"),
        Recipe("salad", Verdict.Green, "fenchel", "vorspeise"),
        Recipe("fish", Verdict.Red, "lachs", "hauptgericht"),
        Recipe("roast", Verdict.Yellow, "huhn", "hauptgericht"),
        Recipe("cake", Verdict.Red, "nuss", "dessert"),
    ];

    [Fact]
    public void AChosenDishThatTurnedRed_GivesWayToTheBestOfItsCourse()
    {
        PlannedMeal[] plan = [Meal("soup"), Meal("fish")];

        var exchanges = EveningMenu.Refit(List, NoExtras, plan, ["m-soup", "m-fish"], Day, MealSlot.Dinner);

        Assert.Equal(["fish>roast"], Pairs(exchanges));
    }

    [Fact]
    public void ADishTheHouseholdPlanned_Stays()
    {
        PlannedMeal[] plan = [Meal("soup"), Meal("fish")];

        Assert.Empty(EveningMenu.Refit(List, NoExtras, plan, ["m-soup"], Day, MealSlot.Dinner));
    }

    [Fact]
    public void ACourseWithNothingElse_StaysAsItIs()
    {
        PlannedMeal[] plan = [Meal("fish"), Meal("cake")];

        var exchanges = EveningMenu.Refit(List, NoExtras, plan, ["m-fish", "m-cake"], Day, MealSlot.Dinner);

        Assert.Equal(["fish>roast"], Pairs(exchanges));
    }

    [Fact]
    public void TheDishThatComes_IsNotOneOfThatDay()
    {
        RecipeListItem[] list = [.. List.Where(r => r.Id != "roast"), Recipe("stew", Verdict.Green, "rind", "hauptgericht"), Recipe("pie", Verdict.Yellow, "lauch", "hauptgericht")];
        PlannedMeal[] plan = [Meal("fish"), Meal("stew") with { Meal = MealSlot.Lunch }];

        var exchanges = EveningMenu.Refit(list, NoExtras, plan, ["m-fish"], Day, MealSlot.Dinner);

        Assert.Equal(["fish>pie"], Pairs(exchanges));
    }

    [Fact]
    public void ACookedDish_AndAnotherMeal_AreLeftAlone()
    {
        PlannedMeal[] plan = [Meal("fish") with { Cooked = true }, Meal("cake", Day.AddDays(1))];

        Assert.Empty(EveningMenu.Refit(List, NoExtras, plan, ["m-fish", "m-cake"], Day, MealSlot.Dinner));
    }
}
