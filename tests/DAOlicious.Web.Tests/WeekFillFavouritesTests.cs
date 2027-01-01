using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Fill the week" with what the party thinks of its dishes (docs/features/week-fill.md).</summary>
public sealed class WeekFillFavouritesTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Rated = new(2026, 11, 1);
    private static readonly PersonProfile Alex = new("a", "Alex", IntoleranceSettings.Default);
    private static readonly PersonProfile Sam = new("s", "Sam", IntoleranceSettings.Default);
    private static readonly PersonProfile[] Party = [Alex, Sam];

    private static RecipeListItem Recipe(string id, Verdict verdict = Verdict.Green, string tag = "hauptgericht") =>
        new(id, id, "manual", verdict, false, [], Tags: [tag]);

    private static RecipeExtras Stars(string id, int alex, int sam, params TriedEntry[] tried) =>
        new(id, Tried: tried.Length == 0 ? null : tried, Ratings: [new RatingEntry(Alex.Id, alex, Rated), new RatingEntry(Sam.Id, sam, Rated)]);

    private static Dictionary<string, RecipeExtras> Extras(params RecipeExtras[] extras) =>
        extras.ToDictionary(e => e.RecipeId, StringComparer.Ordinal);

    private static List<string> Fill(IReadOnlyList<RecipeListItem> recipes, Dictionary<string, RecipeExtras> extras, IReadOnlyList<PlannedMeal>? plan = null, DateOnly? week = null) =>
        [.. WeekFill.Suggest(recipes, extras, plan ?? [], week ?? Monday, week ?? Monday, mode: WeekFillMode.For(extras, Party)).Select(p => p.Recipe.Id)];

    [Fact]
    public void Yellow_NeedsFourOrFiveStarsFromEveryone()
    {
        RecipeListItem[] recipes =
        [
            Recipe("one-three", Verdict.Yellow), Recipe("only-alex", Verdict.Yellow),
            Recipe("unrated", Verdict.Yellow), Recipe("both", Verdict.Yellow),
        ];
        var extras = Extras(
            Stars("both", 5, 4),
            Stars("one-three", 5, 3),
            new RecipeExtras("only-alex", Ratings: [new RatingEntry(Alex.Id, 5, Rated)]));

        Assert.Equal(["both"], Fill(recipes, extras));
    }

    [Fact]
    public void WhatSomeoneDidNotTolerate_NeverComes()
    {
        RecipeListItem[] recipes = [Recipe("fine"), Recipe("liked-but-not-tolerated"), Recipe("not-tolerated"), Recipe("taken-back"), Recipe("guest-only")];
        var extras = Extras(
            Stars("liked-but-not-tolerated", 5, 5, new TriedEntry(Sam.Id, false, Rated)),
            new RecipeExtras("not-tolerated", Tried: [new TriedEntry(Alex.Id, false, Rated)]),
            new RecipeExtras("taken-back", Tried: [new TriedEntry(Sam.Id, true, Rated, At: DateTimeOffset.UnixEpoch, Withdrawn: true)]),
            new RecipeExtras("guest-only", Tried: [new TriedEntry("guest", false, Rated)]));

        Assert.Equal(["fine", "guest-only"], Fill(recipes, extras).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Yellow_OnlyAsAFavourite_AfterTheGreenOnes_RedNever()
    {
        RecipeListItem[] recipes =
        [
            Recipe("unchecked", Verdict.Yellow) with { Unchecked = ["Pfeffer"] }, Recipe("adapted", Verdict.Yellow),
            Recipe("green"), Recipe("red", Verdict.Red), Recipe("yellow-unrated", Verdict.Yellow),
        ];
        var extras = Extras(Stars("unchecked", 5, 5), Stars("adapted", 5, 5), Stars("green", 5, 5), Stars("red", 5, 5));

        Assert.Equal(["green", "adapted", "unchecked"], Fill(recipes, extras));
    }

    [Fact]
    public void ToChooseFrom_EveryYellowDishMayCome_AfterTheGreenOnes()
    {
        RecipeListItem[] recipes = [Recipe("yellow", Verdict.Yellow), Recipe("red", Verdict.Red), Recipe("green")];

        var picks = DayPicks.For(recipes, [], Extras(), [], [Monday], WeekFillMode.For(Extras(), Party, toChoose: true));

        Assert.Equal(["green", "yellow"], picks[Monday].Select(r => r.Id));
    }

    [Fact]
    public void AFavouriteSoup_NeverTakesTheEveningOfAMainDish()
    {
        RecipeListItem[] recipes = [Recipe("soup", Verdict.Green, "suppe"), Recipe("main")];

        Assert.Equal(["main", "soup"], Fill(recipes, Extras(Stars("soup", 5, 5))));
    }

    [Fact]
    public void PlannedThisOrLastWeek_StaysOut()
    {
        RecipeListItem[] recipes = [Recipe("planned"), Recipe("free")];
        PlannedMeal[] plan = [new("m1", Monday.AddDays(-2), MealSlot.Dinner, "planned", "planned", "alle")];

        Assert.Equal(["free"], Fill(recipes, Extras(Stars("planned", 5, 5)), plan));
    }

    [Fact]
    public void Order_IsStableForAWeek_AndChangesWithTheWeek()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 20).Select(i => Recipe($"r{i}"))];
        var extras = Extras([.. recipes.Take(8).Select(r => Stars(r.Id, 5, 5))]);

        Assert.Equal(Fill(recipes, extras), Fill(recipes, extras));
        Assert.NotEqual(Fill(recipes, extras), Fill(recipes, extras, week: Monday.AddDays(7)));
    }

    [Fact]
    public void Plain_IsTheDefault_AndKeepsOnlyGreen()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 10).Select(i => Recipe($"r{i}", i % 3 == 0 ? Verdict.Yellow : Verdict.Green))];

        var byDefault = WeekFill.Suggest(recipes, Extras(), [], Monday, Monday);

        Assert.Equal(byDefault, WeekFill.Suggest(recipes, Extras(), [], Monday, Monday, mode: WeekFillMode.Plain));
        Assert.All(byDefault, p => Assert.Equal(Verdict.Green, p.Recipe.Verdict));
    }
}
