using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The dishes a day of the week plan offers to plan with one tap (docs/features/week-fill.md).</summary>
public sealed class DayPicksTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    private static RecipeListItem Recipe(string id, string? main = null, Verdict verdict = Verdict.Green, string tag = "hauptgericht") =>
        new(id, id, "manual", verdict, false, [], Tags: [tag], MainIngredients: main is null ? null : [main]);

    private static PlannedMeal Meal(string recipe, MealSlot slot, int day = 0) => new($"{recipe}{day}", Monday.AddDays(day), slot, recipe, recipe, "alle");

    private static IReadOnlyDictionary<DateOnly, IReadOnlyList<RecipeListItem>> Picks(IReadOnlyList<RecipeListItem> recipes, IReadOnlyList<PlannedMeal> plan, params DateOnly[] days) =>
        DayPicks.For(recipes, [], NoExtras, plan, days, WeekFillMode.Plain);

    [Fact]
    public void EachDay_OffersThreeFittingDishes_OtherOnesThanTheDayBefore()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 6).Select(i => Recipe($"r{i}")), Recipe("yellow", verdict: Verdict.Yellow), Recipe("cake", tag: "dessert")];

        var picks = Picks(recipes, [], Monday, Monday.AddDays(1));

        Assert.All(picks.Values, dishes => Assert.Equal(3, dishes.Count));
        Assert.Empty(picks[Monday].Select(d => d.Id).Intersect(picks[Monday.AddDays(1)].Select(d => d.Id)));
        Assert.All(picks.Values.SelectMany(d => d), d => Assert.StartsWith("r", d.Id, StringComparison.Ordinal));
    }

    [Fact]
    public void WhatRepeatsAMainIngredientOfTheDayBefore_ComesLast()
    {
        RecipeListItem[] recipes = [Recipe("rice-1", "Reis"), Recipe("beans", "Bohnen"), Recipe("rice-2", "Reis"), Recipe("planned", "Reis")];

        var picks = Picks(recipes, [Meal("planned", MealSlot.Dinner)], Monday.AddDays(1))[Monday.AddDays(1)];

        Assert.Equal("beans", picks[0].Id);
        Assert.Equal(3, picks.Count);
    }

    [Fact]
    public void WithoutFittingDishes_ADayOffersNone() => Assert.Empty(Picks([], [], Monday)[Monday]);

    [Fact]
    public void MealFor_DinnerThenLunchThenNothing()
    {
        Assert.Equal(MealSlot.Dinner, DayPicks.MealFor([]));
        Assert.Equal(MealSlot.Dinner, DayPicks.MealFor([Meal("a", MealSlot.Lunch)]));
        Assert.Equal(MealSlot.Lunch, DayPicks.MealFor([Meal("a", MealSlot.Dinner)]));
        Assert.Null(DayPicks.MealFor([Meal("a", MealSlot.Dinner), Meal("b", MealSlot.Lunch)]));
    }
}
