using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>"Thaw it in the fridge tonight": tomorrow's meals and frozen fish or meat at home.</summary>
public sealed class ThawingTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static readonly Dictionary<string, LeftoverRole> NoLeftovers = [];

    private static PlannedMeal Meal(string id, string day, MealSlot slot = MealSlot.Dinner, bool fromFreezer = false, bool done = false) =>
        new(id, DateOnly.Parse(day, CultureInfo.InvariantCulture), slot, "r", "R", "alle", FromFreezer: fromFreezer, FreezerDone: done);

    private static FlaggedIngredientDto Flag(string name, bool fresh, string? canonical = null) =>
        new(name, "defining", "Uncertain", [], fresh, "None", null, CanonicalName: canonical);

    private static RecipeDetail Recipe(params FlaggedIngredientDto[] flags) =>
        new("r", "R", "manual", Verdict.Green, HasUnfixableCore: false, Ingredients: [], Flags: flags, Instructions: []);

    private static PantryItem Row(string name, string department) =>
        new(ShoppingList.KeyOf(name), name, [], department, Today);

    [Fact]
    public void Tomorrow_OnlyTomorrowsMeals_InMealOrder()
    {
        var meals = Thawing.Tomorrow(
        [
            Meal("today", "2026-12-08"),
            Meal("dinner", "2026-12-09"),
            Meal("lunch", "2026-12-09", MealSlot.Lunch),
            Meal("later", "2026-12-10"),
        ], Today, NoLeftovers);

        Assert.Equal(["lunch", "dinner"], meals.Select(m => m.Id));
    }

    [Fact]
    public void Tomorrow_FromFreezer_UntilTakenOut()
    {
        var meals = Thawing.Tomorrow(
            [Meal("frozen", "2026-12-09", fromFreezer: true), Meal("out", "2026-12-09", MealSlot.Lunch, fromFreezer: true, done: true)],
            Today, NoLeftovers);

        Assert.Equal(["frozen"], meals.Select(m => m.Id));
    }

    [Fact]
    public void Tomorrow_LeftoversFromToday_Skipped()
    {
        var meals = Thawing.Tomorrow(
            [Meal("cooked", "2026-12-08"), Meal("leftover", "2026-12-09")],
            Today,
            new Dictionary<string, LeftoverRole> { ["cooked"] = LeftoverRole.CookedAhead, ["leftover"] = LeftoverRole.FromYesterday });

        Assert.Empty(meals);
    }

    [Fact]
    public void FrozenAtHome_FreshnessDependentLinesWithAFrozenRow()
    {
        var recipe = Recipe(Flag("Lachsfilet", true, "lachs"), Flag("Hackfleisch", true, "hackfleisch"), Flag("Erbsen", false, "erbsen"));
        IReadOnlyList<PantryItem> pantry = [Row("Lachs", "frozen"), Row("Hackfleisch", "meat-fish"), Row("Erbsen", "frozen")];

        Assert.Equal(["Lachsfilet"], Thawing.FrozenAtHome(recipe, pantry));
    }

    [Fact]
    public void FrozenAtHome_CookedDishRows_DoNotCount()
    {
        var recipe = Recipe(Flag("Lachs", true, "lachs"));
        IReadOnlyList<PantryItem> pantry = [new(Freezer.Key("lachs"), "Lachs", [new(2, null)], Freezer.Department, Today, Source: Freezer.Cooked)];

        Assert.Empty(Thawing.FrozenAtHome(recipe, pantry));
    }

    [Fact]
    public void FreshItems_LeaveOutWhatIsFrozenAtHome()
    {
        var recipe = Recipe(Flag("Lachs", true, "lachs"), Flag("Crevetten", true, "crevette"));

        Assert.Equal(["Crevetten"], FreshBuying.Items(recipe, [Row("Lachs", "frozen")]));
        Assert.Equal(["Lachs", "Crevetten"], FreshBuying.Items(recipe, [Row("Lachs", "meat-fish")]));
    }
}
