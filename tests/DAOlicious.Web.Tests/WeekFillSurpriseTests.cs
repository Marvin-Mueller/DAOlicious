using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>"Surprise me" (docs/features/surprise-me.md): the week from dishes everyone of the party liked.</summary>
public sealed class WeekFillSurpriseTests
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

    private static List<string> Surprise(IReadOnlyList<RecipeListItem> recipes, Dictionary<string, RecipeExtras> extras, IReadOnlyList<PlannedMeal>? plan = null, DateOnly? week = null) =>
        [.. WeekFill.Suggest(recipes, extras, plan ?? [], week ?? Monday, week ?? Monday, mode: WeekFillMode.Liked(extras, Party)).Select(p => p.Recipe.Id)];

    [Fact]
    public void Liked_PicksOnlyDishesEveryoneGaveFourOrFiveStars()
    {
        RecipeListItem[] recipes = [Recipe("both"), Recipe("one-three"), Recipe("only-alex"), Recipe("unrated")];
        var extras = Extras(
            Stars("both", 5, 4),
            Stars("one-three", 5, 3),
            new RecipeExtras("only-alex", Ratings: [new RatingEntry(Alex.Id, 5, Rated)]));

        Assert.Equal(["both"], Surprise(recipes, extras));
    }

    [Fact]
    public void Liked_LeavesOutDishesSomeoneDidNotTolerate()
    {
        RecipeListItem[] recipes = [Recipe("fine"), Recipe("not-tolerated"), Recipe("tolerated")];
        var extras = Extras(
            Stars("fine", 4, 4),
            Stars("not-tolerated", 5, 5, new TriedEntry(Sam.Id, false, Rated)),
            Stars("tolerated", 5, 5, new TriedEntry(Sam.Id, true, Rated)));

        Assert.Equal(["fine", "tolerated"], Surprise(recipes, extras).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Liked_LeavesOutDishesWhoseAllGoodComplaintsTookBack()
    {
        RecipeListItem[] recipes = [Recipe("fine"), Recipe("taken-back")];
        var extras = Extras(
            Stars("fine", 4, 4),
            Stars("taken-back", 4, 4, new TriedEntry(Sam.Id, true, Rated, At: DateTimeOffset.UnixEpoch, Withdrawn: true)));

        Assert.Equal(["fine"], Surprise(recipes, extras));
    }

    [Fact]
    public void Liked_AnswerOfSomeoneOutsideThePartyDoesNotCount()
    {
        RecipeListItem[] recipes = [Recipe("dish")];
        var extras = Extras(Stars("dish", 5, 5, new TriedEntry("guest", false, Rated)));

        Assert.Equal(["dish"], Surprise(recipes, extras));
    }

    [Fact]
    public void Liked_AdaptedBeforeUnchecked()
    {
        RecipeListItem[] recipes = [Recipe("unchecked", Verdict.Yellow) with { Unchecked = ["Pfeffer"] }, Recipe("adapted", Verdict.Yellow)];
        var extras = Extras(Stars("unchecked", 5, 5), Stars("adapted", 5, 5));

        Assert.Equal(["adapted", "unchecked"], Surprise(recipes, extras));
    }

    [Fact]
    public void Liked_GreenBeforeYellow_NeverRed()
    {
        RecipeListItem[] recipes =
        [
            Recipe("yellow-1", Verdict.Yellow), Recipe("red", Verdict.Red), Recipe("green-1"),
            Recipe("yellow-2", Verdict.Yellow), Recipe("green-2"),
        ];
        var extras = Extras([.. recipes.Select(r => Stars(r.Id, 5, 5))]);

        var picks = Surprise(recipes, extras);

        Assert.Equal(4, picks.Count);
        Assert.Equal(["green-1", "green-2"], picks.Take(2).Order(StringComparer.Ordinal));
        Assert.Equal(["yellow-1", "yellow-2"], picks.Skip(2).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Liked_MainDishesStillComeBeforeSoups()
    {
        RecipeListItem[] recipes = [Recipe("soup", Verdict.Green, "suppe"), Recipe("yellow-main", Verdict.Yellow)];
        var extras = Extras(Stars("soup", 5, 5), Stars("yellow-main", 5, 5));

        Assert.Equal(["yellow-main", "soup"], Surprise(recipes, extras));
    }

    [Fact]
    public void Liked_SkipsDishesPlannedThisOrLastWeek_AndLeavesTheRestOpen()
    {
        RecipeListItem[] recipes = [Recipe("planned"), Recipe("free"), Recipe("plain-only")];
        var extras = Extras(Stars("planned", 5, 5), Stars("free", 4, 5));
        PlannedMeal[] plan = [new("m1", Monday.AddDays(-2), MealSlot.Dinner, "planned", "planned", "alle")];

        // Seven open evenings, one liked dish free: the rest stays open, no fall back.
        Assert.Equal(["free"], Surprise(recipes, extras, plan));
    }

    [Fact]
    public void Liked_IsStableForAWeek_AndDiffersFromThePlainFill()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 20).Select(i => Recipe($"r{i}"))];
        var extras = Extras([.. recipes.Select(r => Stars(r.Id, 5, 5))]);

        var plain = WeekFill.Suggest(recipes, extras, [], Monday, Monday).Select(p => p.Recipe.Id).ToList();

        Assert.Equal(Surprise(recipes, extras), Surprise(recipes, extras));
        Assert.NotEqual(plain, Surprise(recipes, extras));
        Assert.NotEqual(Surprise(recipes, extras), Surprise(recipes, extras, week: Monday.AddDays(7)));
    }

    [Fact]
    public void Plain_IsTheDefault_AndKeepsOnlyGreen()
    {
        RecipeListItem[] recipes = [.. Enumerable.Range(0, 10).Select(i => Recipe($"r{i}", i % 3 == 0 ? Verdict.Yellow : Verdict.Green))];

        var byDefault = WeekFill.Suggest(recipes, Extras(), [], Monday, Monday);
        var plain = WeekFill.Suggest(recipes, Extras(), [], Monday, Monday, mode: WeekFillMode.Plain);

        Assert.Equal(byDefault, plain);
        Assert.All(plain, p => Assert.Equal(Verdict.Green, p.Recipe.Verdict));
    }

    [Fact]
    public void CanPlan_OnlyWhenALikedDishIsFree()
    {
        RecipeListItem[] recipes = [Recipe("dish"), Recipe("other")];
        var extras = Extras(Stars("dish", 5, 5));
        var mode = WeekFillMode.Liked(extras, Party);
        PlannedMeal[] planned = [new("m1", Monday, MealSlot.Dinner, "dish", "dish", "alle")];

        Assert.True(mode.CanPlan(recipes, extras, [], Monday));
        Assert.False(mode.CanPlan(recipes, extras, planned, Monday));
        Assert.False(WeekFillMode.Liked(Extras(), Party).CanPlan(recipes, Extras(), [], Monday));
    }

    [Theory]
    [InlineData("geschmeckt", true)]
    [InlineData("Geschmeckt", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLiked_OnlyTheExactFormValue(string? value, bool expected) =>
        Assert.Equal(expected, WeekFillMode.IsLiked(value));
}
