using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Another dish" for a planned meal (docs/features/week-fill.md): which one comes, and what cannot be exchanged.</summary>
public sealed class WeekSwapTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];
    private static readonly Dictionary<string, PlannedMeal> NoBatch = [];

    private static RecipeListItem Recipe(string id, string? main = null, Verdict verdict = Verdict.Green, string tag = "hauptgericht") =>
        new(id, id, "manual", verdict, false, [], Tags: [tag], MainIngredients: main is null ? null : [main]);

    private static PlannedMeal Dinner(string id, string recipe, int day = 0) => new(id, Monday.AddDays(day), MealSlot.Dinner, recipe, recipe, "alle");

    private static string? Next(IReadOnlyList<RecipeListItem> recipes, PlannedMeal meal, params PlannedMeal[] others) =>
        WeekSwap.Next(recipes, [], NoExtras, [meal, .. others], meal, WeekFillMode.Plain)?.Id;

    [Fact]
    public void SwappingOnAndOn_ShowsEveryDishOnce_ThenComesRound()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 5).Select(i => Recipe($"r{i}"))];
        var meal = Dinner("m", "r0");
        List<string> seen = [];
        for (var i = 0; i < 5; i++)
        {
            meal = meal with { RecipeId = Next(recipes, meal)! };
            seen.Add(meal.RecipeId);
        }

        Assert.Equal(5, seen.Distinct().Count());
        Assert.Equal("r0", seen[^1]);
    }

    [Fact]
    public void NeverADishOfThisWeek_NorOneThatDoesNotFit()
    {
        RecipeListItem[] recipes = [Recipe("now"), Recipe("friday"), Recipe("yellow", verdict: Verdict.Yellow), Recipe("cake", tag: "dessert"), Recipe("free")];

        Assert.Equal("free", Next(recipes, Dinner("m", "now"), Dinner("f", "friday", 4)));
        Assert.Null(Next(recipes[..4], Dinner("m", "now"), Dinner("f", "friday", 4)));
    }

    [Fact]
    public void PrefersAnotherMainIngredientThanTheDayAfter()
    {
        RecipeListItem[] recipes = [Recipe("now"), Recipe("rice-1", "Reis"), Recipe("rice-2", "Reis"), Recipe("rice-3", "Reis"), Recipe("beans", "Bohnen"), Recipe("tomorrow", "Reis")];

        Assert.Equal("beans", Next(recipes, Dinner("m", "now"), Dinner("t", "tomorrow", 1)));
        Assert.NotNull(Next(recipes[..4], Dinner("m", "now"), Dinner("t", "tomorrow", 1)));
    }

    [Fact]
    public void ADishThatIsNotOnTheListAnyMore_CanStillBeExchanged() =>
        Assert.Equal("free", Next([Recipe("free")], Dinner("m", "gone")));

    [Fact]
    public void CanSwap_OnlyADinnerCookedForItself()
    {
        var meal = Dinner("m", "r");
        string[] main = ["hauptgericht"];

        Assert.True(WeekSwap.CanSwap(meal, NoBatch, [], main, Monday));
        Assert.True(WeekSwap.CanSwap(meal with { Meal = MealSlot.Lunch }, NoBatch, [], [], Monday));
        Assert.False(WeekSwap.CanSwap(meal with { Meal = MealSlot.Breakfast }, NoBatch, [], main, Monday));
        Assert.False(WeekSwap.CanSwap(meal, NoBatch, [], ["dessert"], Monday));
        Assert.False(WeekSwap.CanSwap(meal, NoBatch, [], main, Monday.AddDays(1)));
        Assert.False(WeekSwap.CanSwap(meal with { FreezerPortions = 2 }, NoBatch, [], main, Monday));
        Assert.False(WeekSwap.CanSwap(meal with { Cooked = true }, NoBatch, [], main, Monday));
        Assert.False(WeekSwap.CanSwap(meal with { FromFreezer = true }, NoBatch, [], main, Monday));
        Assert.False(WeekSwap.CanSwap(meal, NoBatch, [new Occasion("o", Monday, MealSlot.Dinner, "Fest", new TimeOnly(18, 0))], main, Monday));
        Assert.True(WeekSwap.CanSwap(meal, NoBatch, [new Occasion("o", Monday, MealSlot.Lunch, "Fest", new TimeOnly(12, 0))], main, Monday));
        var later = Dinner("later", "r", 1);
        var batch = new Dictionary<string, PlannedMeal>(StringComparer.Ordinal) { [later.Id] = meal };
        Assert.False(WeekSwap.CanSwap(meal, batch, [], main, Monday));
        Assert.False(WeekSwap.CanSwap(later, batch, [], main, Monday));
    }
}
