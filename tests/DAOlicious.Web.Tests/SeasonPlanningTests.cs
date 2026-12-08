using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>Wish 19c: the "In season" filter of the list and the seasonal preference of "Fill the week".</summary>
public sealed class SeasonPlanningTests
{
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];

    /// <summary>A Wednesday in December; the rest of the week is open.</summary>
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static RecipeSeason Months(params int[] months) => new(SeasonMask.Of(months), new Dictionary<int, int>());

    private static RecipeListItem Recipe(string id, RecipeSeason? season = null, string tag = "hauptgericht", string[]? mains = null) =>
        new(id, id, "manual", Verdict.Green, false, [], Tags: [tag], MainIngredients: mains, Season: season);

    [Fact]
    public void Filter_KeepsOnlyRecipesInSeasonThisMonth()
    {
        RecipeListItem[] recipes =
        [
            Recipe("leeks", Months(10, 11, 12, 1)),
            Recipe("asparagus", Months(4, 5, 6)),
            Recipe("neutral"),
        ];
        var view = new RecipeListView(OnlyInSeason: true);

        Assert.Equal(["leeks"], view.Apply(recipes, NoExtras, month: 12).Select(r => r.Id));
        Assert.Equal(["asparagus"], view.Apply(recipes, NoExtras, month: 5).Select(r => r.Id));
        // Without a month nothing counts as in season.
        Assert.Empty(view.Apply(recipes, NoExtras));
        // Off: everything stays.
        Assert.Equal(3, new RecipeListView().Apply(recipes, NoExtras, month: 12).Count);
    }

    [Fact]
    public void Filter_IsReadFromAndWrittenToTheUrl_CountedAndReset()
    {
        var query = new QueryCollection(new Dictionary<string, StringValues> { ["saison"] = "1", ["favoriten"] = "1" });
        var view = RecipeListView.From(query);

        Assert.True(view.OnlyInSeason);
        Assert.Equal(2, view.FilterCount);
        Assert.Contains("saison=1", view.Url(), StringComparison.Ordinal);
        Assert.False(view.WithoutFilters().OnlyInSeason);
        Assert.DoesNotContain("saison", view.WithoutFilters().Url(), StringComparison.Ordinal);
        Assert.False(RecipeListView.From(new QueryCollection(new Dictionary<string, StringValues> { ["saison"] = "ja" })).OnlyInSeason);
    }

    [Fact]
    public void FillTheWeek_PrefersInSeasonWithinTheBestCategory()
    {
        // Many main dishes, so the weekly shuffle alone would rarely start with the seasonal one.
        RecipeListItem[] recipes =
        [
            .. Enumerable.Range(0, 20).Select(i => Recipe($"main{i}", mains: [$"m{i}"])),
            Recipe("leek-gratin", Months(12), mains: ["lauch"]),
        ];

        var picks = WeekFill.Suggest(recipes, NoExtras, [], Monday, Today);

        Assert.Equal("leek-gratin", picks[0].Recipe.Id);
        Assert.Equal(Today, picks[0].Day);
    }

    [Fact]
    public void FillTheWeek_SeasonNeverLiftsASoupAboveAMainDish()
    {
        RecipeListItem[] recipes = [Recipe("main"), Recipe("leek-soup", Months(12), "suppe")];

        var picks = WeekFill.Suggest(recipes, NoExtras, [], Monday, Today).Select(p => p.Recipe.Id);

        Assert.Equal(["main", "leek-soup"], picks);
    }

    [Fact]
    public void FillTheWeek_SeasonDoesNotBeatVariety()
    {
        // Thursday has a leek dish planned already; the seasonal leek gratin must not sit next to it on Wednesday.
        RecipeListItem[] recipes = [Recipe("planned-leek", mains: ["lauch"]), Recipe("leek-gratin", Months(12), mains: ["lauch"]), Recipe("pasta", mains: ["nudeln"])];
        PlannedMeal[] plan = [new("x", Today.AddDays(1), MealSlot.Dinner, "planned-leek", "planned-leek", "alle")];

        var first = WeekFill.Suggest(recipes, NoExtras, plan, Monday, Today)[0];

        Assert.Equal(Today, first.Day);
        Assert.Equal("pasta", first.Recipe.Id);
    }

    [Fact]
    public void FillTheWeek_UsesTheMonthOfEachEvening()
    {
        // The week of 28 December runs into January: an evening in January prefers what is fresh then.
        var monday = new DateOnly(2026, 12, 28);
        RecipeListItem[] recipes =
        [
            .. Enumerable.Range(0, 20).Select(i => Recipe($"main{i}", mains: [$"m{i}"])),
            Recipe("january-only", Months(1), mains: ["topinambur"]),
        ];

        var picks = WeekFill.Suggest(recipes, NoExtras, [], monday, monday);

        var january = picks.Single(p => p.Recipe.Id == "january-only");
        Assert.Equal(new DateOnly(2027, 1, 1), january.Day);
    }
}
