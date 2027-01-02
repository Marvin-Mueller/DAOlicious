using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Pure week-plan logic: weeks, ordering, shopping entries per meal and party.</summary>
public sealed class MealPlanTests
{
    private static readonly ShoppingPerson LactoseOnly = new("Robin", new IntoleranceSettings(false, true, true));
    private static readonly ShoppingPerson Guest = new("Gast", new IntoleranceSettings(false, false, true));

    private static int _next;
    private static string NewId() => $"m{Interlocked.Increment(ref _next)}";

    private static RecipeDetail Gratin() => new(
        "gratin", "Kartoffelgratin", "manual", Verdict.Yellow, HasUnfixableCore: false,
        Ingredients:
        [
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
        ],
        Flags:
        [
            new("Sahne", "supporting", "WellTolerated", [], false, "High",
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne"),
        ],
        Instructions: []);

    private static PlannedMeal Meal(string id, string day, MealSlot slot) =>
        new(id, DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture), slot, "r" + id, "R" + id, "alle");

    [Theory]
    [InlineData("2026-12-07", "2026-12-07")] // Monday
    [InlineData("2026-12-09", "2026-12-07")]
    [InlineData("2026-12-13", "2026-12-07")] // Sunday belongs to the week before
    [InlineData("2027-01-01", "2026-12-28")] // across the year
    public void WeekStart_IsMonday(string day, string monday) =>
        Assert.Equal(DateOnly.Parse(monday, System.Globalization.CultureInfo.InvariantCulture),
            MealPlan.WeekStart(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Days_AreSevenFromMonday()
    {
        var days = MealPlan.Days(new DateOnly(2026, 12, 7));
        Assert.Equal(7, days.Count);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        Assert.Equal(DayOfWeek.Sunday, days[6].DayOfWeek);
    }

    [Fact]
    public void InWeek_FiltersAndOrdersByDayThenMeal()
    {
        var entries = new[]
        {
            Meal("a", "2026-12-08", MealSlot.Dinner),
            Meal("b", "2026-12-14", MealSlot.Lunch), // next week
            Meal("c", "2026-12-08", MealSlot.Breakfast),
            Meal("d", "2026-12-06", MealSlot.Dinner), // week before
            Meal("e", "2026-12-07", MealSlot.Dinner),
        };

        Assert.Equal(["e", "c", "a"], MealPlan.InWeek(entries, new DateOnly(2026, 12, 7)).Select(e => e.Id));
    }

    [Fact]
    public void ShoppingEntries_SwapPerParty_AndCountARepeatedRecipeTwice()
    {
        var gratin = Gratin();
        var byRecipe = MealPlan.ShoppingEntries(
            [new PlannedCooking(gratin, [LactoseOnly]), new PlannedCooking(gratin, [Guest])], NewId);

        var entries = Assert.Single(byRecipe).Value;
        var lines = ShoppingList.Merge(entries);

        // Robin's evening gets lactose-free cream, the guest's the original; potatoes add up.
        Assert.Contains(lines, l => l.Name == "Laktosefreie Sahne" && l.Quantity == "200 ml");
        Assert.Contains(lines, l => l.Name == "Sahne" && l.Quantity == "200 ml");
        Assert.Contains(lines, l => l.Name == "Kartoffeln" && l.Quantity == "1600 g");
    }

    [Fact]
    public void ShoppingEntries_ScaleEachMealToItsParty_AndCountThePortionsTogether()
    {
        var gratin = Gratin() with { Servings = 4 };
        var byRecipe = MealPlan.ShoppingEntries(
            [new PlannedCooking(gratin, [Guest]), new PlannedCooking(gratin, [Guest, LactoseOnly])], NewId);

        var entries = Assert.Single(byRecipe).Value;

        // 1 of 4 portions plus 2 of 4: 200 g + 400 g of the 800 g.
        Assert.Contains(ShoppingList.Merge(entries), l => l.Name == "Kartoffeln" && l.Quantity == "600 g");
        Assert.All(entries, e => Assert.Equal(3, e.Portions));
    }

    [Fact]
    public void ShoppingEntries_HouseholdServingsOverrideTheRecipe()
    {
        var byRecipe = MealPlan.ShoppingEntries(
            [new PlannedCooking(Gratin() with { Servings = 4 }, [Guest])], NewId, _ => 2);

        Assert.Contains(ShoppingList.Merge(Assert.Single(byRecipe).Value), l => l.Name == "Kartoffeln" && l.Quantity == "400 g");
    }

    [Fact]
    public void ShoppingEntries_CookingForLeftovers_BuysAllPortionsOnce()
    {
        // Cooked on Monday for the guest and both people eating Tuesday's leftovers.
        var byRecipe = MealPlan.ShoppingEntries(
            [new PlannedCooking(Gratin() with { Servings = 4 }, [Guest, LactoseOnly], Portions: 3, Meals: 2)], NewId);

        var entries = Assert.Single(byRecipe).Value;
        Assert.Contains(ShoppingList.Merge(entries), l => l.Name == "Kartoffeln" && l.Quantity == "600 g");
        Assert.All(entries, e => Assert.Equal(3, e.Portions));
    }

    [Fact]
    public void ShoppingEntries_ChildPortions_BuyWholePortionsRoundedUp()
    {
        // Two adults and a toddler eat 2.5 portions: bought as 3 of the recipe's 4 (docs/features/kids.md).
        var cooking = new PlannedCooking(Gratin() with { Servings = 4 }, [Guest, LactoseOnly], Portions: 2.5);
        var byRecipe = MealPlan.ShoppingEntries([cooking], NewId);

        Assert.Equal(3, cooking.Headcount);
        var entries = Assert.Single(byRecipe).Value;
        Assert.Contains(ShoppingList.Merge(entries), l => l.Name == "Kartoffeln" && l.Quantity == "600 g");
        Assert.All(entries, e => Assert.Equal(3, e.Portions));
    }

    [Fact]
    public void Headcount_WithoutPortions_IsOnePerPerson() =>
        Assert.Equal(2, new PlannedCooking(Gratin(), [Guest, LactoseOnly]).Headcount);

    [Fact]
    public void ShoppingEntries_CookingForLeftovers_WithoutServings_BuysTheRecipePerMeal()
    {
        var byRecipe = MealPlan.ShoppingEntries([new PlannedCooking(Gratin(), [Guest], Portions: 2, Meals: 2)], NewId);

        Assert.Contains(ShoppingList.Merge(Assert.Single(byRecipe).Value), l => l.Name == "Kartoffeln" && l.Quantity == "1600 g");
    }

    [Fact]
    public void ShoppingEntries_Empty_IsEmpty() => Assert.Empty(MealPlan.ShoppingEntries([], NewId));
}
