using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Where the learned taste orders dishes that suit equally well: "Fill the week" and the recipe list
/// (docs/features/learned-taste.md).
/// </summary>
public sealed class TasteOrderTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-taste-order-");
    private const string Kim = "kim";
    private const string Luca = "luca";

    /// <summary>A Monday, so the whole week is open.</summary>
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly Dictionary<string, RecipeExtras> NoExtras = [];
    private static readonly string[] MainIngredients = ["pilz", "lachs", "linse", "kürbis", "huhn"];

    /// <summary>Six main dishes per main ingredient, all green.</summary>
    private static readonly RecipeListItem[] Recipes =
        [.. MainIngredients.SelectMany(main => Enumerable.Range(1, 6).Select(i => Recipe($"{main}-{i}", main)))];

    private static RecipeListItem Recipe(string id, string main, Verdict verdict = Verdict.Green) =>
        new(id, id, "manual", verdict, false, [], Tags: ["hauptgericht"], CanonicalNames: ["zwiebel", "salz", main, $"beilage {id}"], MainIngredients: [main]);

    private static PersonProfile Person(string id, params string[] dislikes) => new(id, id, IntoleranceSettings.Default, dislikes);

    private static RecipeExtras Stars(string recipe, string person, int stars) =>
        new(recipe, Ratings: [new RatingEntry(person, stars, Monday.AddDays(-30))]);

    private static Dictionary<string, RecipeExtras> Praise(string person, string main, int stars = 5) =>
        Enumerable.Range(1, 3).ToDictionary(i => $"{main}-{i}", i => Stars($"{main}-{i}", person, stars));

    private static LearnedTaste Learn(PersonProfile[] people, Dictionary<string, RecipeExtras> extras, RecipeListItem[]? recipes = null) =>
        LearnedTaste.Learn(people, [.. (recipes ?? Recipes).Select(r => TasteDish.Of(r, extras.GetValueOrDefault(r.Id)))], extras, [], []);

    private static string MainOf(RecipeListItem recipe) => recipe.MainIngredients![0];

    private static List<(DateOnly Day, RecipeListItem Recipe)> Fill(
        LearnedTaste taste, Dictionary<string, RecipeExtras> extras, RecipeListItem[]? recipes = null, DateOnly? week = null, bool favourites = true, WeekFillBudget? budget = null)
    {
        var start = week ?? Monday;
        return [.. WeekFill.Fill(recipes ?? Recipes, extras, [], start, start, budget: budget, taste: new WeekFillTaste(taste, extras, start, favourites)).Picks];
    }

    [Fact]
    public void Fill_WithoutAnythingLearned_IsThePlainFill()
    {
        var plain = WeekFill.Suggest(Recipes, NoExtras, [], Monday, Monday);

        Assert.Equal(plain, Fill(Learn([Person(Kim)], NoExtras), NoExtras));
        Assert.Equal(plain, Fill(LearnedTaste.Nothing, NoExtras));
    }

    [Fact]
    public void ADaysDishes_HaveOneForEachPerson_AndSomethingNew()
    {
        var extras = Praise(Kim, "pilz").Concat(Praise(Luca, "lachs")).ToDictionary();
        var taste = Learn([Person(Kim), Person(Luca)], extras);
        DateOnly[] days = [Monday, Monday.AddDays(1)];

        var picks = DayPicks.For(Recipes, [], extras, [], days, WeekFillMode.Plain, taste);

        Assert.All(picks.Values, dishes =>
        {
            Assert.Equal(["lachs", "pilz"], dishes.Take(2).Select(MainOf).Order());
            Assert.False(extras.ContainsKey(dishes[2].Id));
        });
        Assert.Empty(picks[days[0]].Select(d => d.Id).Intersect(picks[days[1]].Select(d => d.Id)));
    }

    [Fact]
    public void ADaysDishes_PutLastWhatSomebodyDislikes_ButNeverBelowAnotherVerdict()
    {
        RecipeListItem[] recipes = [Recipe("lachs-1", "lachs"), Recipe("pilz-1", "pilz"), Recipe("huhn-1", "huhn"), Recipe("linse-1", "linse", Verdict.Yellow)];
        var taste = Learn([Person(Kim, "lachs")], NoExtras, recipes);

        var dishes = DayPicks.For(recipes, [], NoExtras, [], [Monday], WeekFillMode.For(NoExtras, [Person(Kim)], toChoose: true), taste)[Monday];

        Assert.Equal("lachs-1", dishes[2].Id);
    }

    public void Dispose() => _dir.Dispose();

    /// <summary>Swaps on with the real store, which remembers on the meal what was shown.</summary>
    private List<RecipeListItem> SwapOn(string from, WeekFillTaste wishes, Dictionary<string, RecipeExtras> extras, RecipeListItem[] recipes, int times, WeekFillMode? mode = null)
    {
        var plan = new MealPlanStore(new HouseholdFolder(_dir));
        Assert.True(plan.Add(Monday, MealSlot.Dinner, from, from, Kim, Monday));
        List<RecipeListItem> seen = [];
        for (var i = 0; i < times; i++)
        {
            var meal = plan.GetAll()[0];
            seen.Add(WeekSwap.Next(recipes, [], extras, [meal], meal, mode ?? WeekFillMode.Plain, wishes)!);
            Assert.True(plan.Replace(meal.Id, seen[^1].Id, seen[^1].Title, Monday, swappedAway: true));
        }

        return seen;
    }

    [Theory]
    [InlineData("pilz-1")]
    [InlineData("pilz-4")]
    [InlineData("linse-1")]
    [InlineData("lachs-2")]
    public void AnotherDish_BringsLikedThenOpenThenDisliked_WhateverDishTheMealHolds(string from)
    {
        var extras = Praise(Kim, "pilz");
        var wishes = new WeekFillTaste(Learn([Person(Kim, "lachs")], extras), extras, Monday);

        var seen = SwapOn(from, wishes, extras, Recipes, Recipes.Length - 1);

        Assert.Equal(Recipes.Length - 1, seen.Distinct().Count());
        Assert.NotEqual(from, seen[0].Id);
        int[] steps = [.. seen.Select(r => MainOf(r) switch { "pilz" => 0, "lachs" => 2, _ => 1 })];
        Assert.Equal(steps.Order(), steps);
    }

    /// <summary>With nothing learned the walk starts behind the dish, with something learned in front of it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherDish_ShowsEveryDishOncePerRound_AlsoTheOneItBeganWith(bool learned)
    {
        var extras = learned ? Praise(Kim, "pilz") : NoExtras;
        var wishes = new WeekFillTaste(Learn([Person(Kim)], extras), extras, Monday);

        string[] walk = ["linse-4", .. SwapOn("linse-4", wishes, extras, Recipes, (Recipes.Length * 3) - 1).Select(r => r.Id)];

        Assert.All(walk.Chunk(Recipes.Length), round => Assert.Equal(Recipes.Length, round.Distinct().Count()));
    }

    [Fact]
    public void AnotherDish_ComesRound_AndKeepsVerdictAboveTaste()
    {
        RecipeListItem[] recipes = [.. Recipes, Recipe("pilz-gelb", "pilz", Verdict.Yellow)];
        var extras = Praise(Kim, "pilz");
        var wishes = new WeekFillTaste(Learn([Person(Kim, "lachs")], extras, recipes), extras, Monday);

        var seen = SwapOn("linse-1", wishes, extras, recipes, recipes.Length * 2, WeekFillMode.For(extras, [Person(Kim, "lachs")], toChoose: true)).ConvertAll(r => r.Id);

        // The liked yellow dish stays behind every green one, the disliked ones included.
        Assert.All(Recipes, green => Assert.True(green.Id == "linse-1" || seen.IndexOf(green.Id) < seen.IndexOf("pilz-gelb")));
        Assert.Equal(recipes.Length, seen.Distinct().Count());
        Assert.StartsWith("pilz-", seen[seen.IndexOf("pilz-gelb") + 1], StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherDish_WithNothingLearned_StartsBehindTheDish()
    {
        var plain = SwapOn("linse-1", new WeekFillTaste(LearnedTaste.Nothing, NoExtras, Monday), NoExtras, Recipes, Recipes.Length);

        Assert.Equal(Recipes.Length, plain.Distinct().Count());
        Assert.Equal("linse-1", plain[^1].Id);
    }

    [Fact]
    public void Fill_GivesEachPersonTheirEvenings_AndEveryThirdToSomethingNew()
    {
        var extras = Praise(Kim, "pilz").Concat(Praise(Luca, "lachs")).ToDictionary();
        var taste = Learn([Person(Kim), Person(Luca)], extras);

        var week = Fill(taste, extras);

        Assert.Equal(7, week.Count);
        var wished = week.Where((_, i) => i % 3 != 2).Select(p => MainOf(p.Recipe)).ToList();
        Assert.All(wished, main => Assert.Contains(main, (string[])["pilz", "lachs"]));
        // Both of them, and never the same person two evenings in a row.
        Assert.Contains("pilz", wished);
        Assert.Contains("lachs", wished);
        Assert.All(wished.Zip(wished.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        // The evenings for something new: dishes nobody gave stars.
        Assert.All(week.Where((_, i) => i % 3 == 2), p => Assert.False(extras.ContainsKey(p.Recipe.Id)));
    }

    [Fact]
    public void Fill_TurnsGoOnFromWeekToWeek()
    {
        var extras = Praise(Kim, "pilz").Concat(Praise(Luca, "lachs")).ToDictionary();
        var taste = Learn([Person(Kim), Person(Luca)], extras);

        var first = MainOf(Fill(taste, extras)[0].Recipe);
        var next = MainOf(Fill(taste, extras, week: Monday.AddDays(7))[0].Recipe);

        Assert.NotEqual(first, next);
    }

    [Fact]
    public void Fill_KeepsWhatSomebodyDislikes_ForLast()
    {
        var extras = Praise(Kim, "lachs", stars: 1);
        var taste = Learn([Person(Kim), Person(Luca, "Kürbis")], extras);

        var week = Fill(taste, extras);

        Assert.Equal(7, week.Count);
        Assert.DoesNotContain(week, p => MainOf(p.Recipe) is "lachs" or "kürbis");

        // Nothing is hidden: with only such dishes left they still come.
        RecipeListItem[] onlyDisliked = [.. Recipes.Where(r => MainOf(r) is "lachs" or "kürbis")];
        Assert.Equal(7, Fill(taste, extras, onlyDisliked).Count);
    }

    [Fact]
    public void Fill_RatherRepeatsAnIngredient_ThanPlansWhatSomebodyDislikes()
    {
        RecipeListItem[] recipes = [.. Recipes.Where(r => MainOf(r) is "huhn" or "lachs")];
        var extras = Praise(Kim, "lachs", stars: 1);

        var week = Fill(Learn([Person(Kim)], extras), extras, recipes);

        Assert.All(week.Take(6), p => Assert.Equal("huhn", MainOf(p.Recipe)));
        Assert.Equal("lachs", MainOf(week[6].Recipe));
    }

    [Fact]
    public void Fill_TakesTheSeasonalDish_AmongEquallyWishedOnes()
    {
        // Every liked dish repeats the evening before, so Tuesday goes to the others: the one in season.
        var december = new RecipeSeason(SeasonMask.Of([12]), new Dictionary<int, int>());
        RecipeListItem[] recipes =
        [
            .. Recipes.Where(r => MainOf(r) == "pilz"), .. Recipes.Where(r => MainOf(r) == "linse"),
            Recipe("kürbis-neu", "kürbis") with { Season = december },
        ];
        var extras = Praise(Kim, "pilz");

        var week = Fill(Learn([Person(Kim)], extras), extras, recipes);

        Assert.Equal("pilz", MainOf(week[0].Recipe));
        Assert.Equal("kürbis-neu", week[1].Recipe.Id);
    }

    [Fact]
    public void Fill_NeverPutsALikedYellowDishBeforeAGreenOne()
    {
        RecipeListItem[] recipes = [.. Recipes.Where(r => MainOf(r) == "pilz").Select(r => r with { Verdict = Verdict.Yellow }), .. Recipes.Where(r => r.Id is "lachs-1" or "linse-1")];
        var extras = Praise(Kim, "pilz");
        var taste = Learn([Person(Kim)], extras, recipes);

        var week = WeekFill.Fill(recipes, extras, [], Monday, Monday, mode: WeekFillMode.For(extras, [Person(Kim)]), taste: new WeekFillTaste(taste, extras, Monday)).Picks;

        // Of the Yellow ones only the three liked may come, and only after both Green ones.
        Assert.Equal([Verdict.Green, Verdict.Green, Verdict.Yellow, Verdict.Yellow, Verdict.Yellow], week.Select(p => p.Recipe.Verdict));
        Assert.DoesNotContain(Fill(taste, extras, recipes), p => p.Recipe.Verdict != Verdict.Green);
    }

    [Fact]
    public void Fill_WithABudgetOrTheDice_OnlyKeepsDislikedForLast()
    {
        var extras = Praise(Kim, "pilz").Concat(Praise(Kim, "lachs", stars: 1)).ToDictionary();
        var taste = Learn([Person(Kim)], extras);
        var cheapestFirst = new WeekFillBudget(1000, 0, (r, _) => Array.IndexOf(MainIngredients, MainOf(r)) switch { 1 => 1, 0 => 9, _ => 5 });

        var week = Fill(taste, extras, favourites: false, budget: cheapestFirst);

        // Mushrooms are liked but dear, salmon is cheap but disliked: cost decides among the rest.
        Assert.Equal(7, week.Count);
        Assert.DoesNotContain(week, p => MainOf(p.Recipe) is "lachs" or "pilz");
    }

    [Fact]
    public void Fill_PlansADislikedDishThatFitsTheBudget_BeforeItLeavesTheEveningOpen()
    {
        RecipeListItem[] recipes = [Recipe("teuer", "huhn"), Recipe("günstig", "lachs"), Recipe("günstig-gelb", "linse", Verdict.Yellow)];
        var people = new[] { Person(Kim, "lachs") };
        var budget = new WeekFillBudget(10, 0, (r, _) => r.Id == "teuer" ? 30 : 5);

        var result = WeekFill.Fill(
            recipes, NoExtras, [], Monday, Monday, budget: budget, taste: new WeekFillTaste(Learn(people, NoExtras, recipes), NoExtras, Monday, favourites: false));

        Assert.Equal(["günstig"], result.Picks.Select(p => p.Recipe.Id));
        Assert.True(result.StoppedAtBudget);
    }

    [Fact]
    public void Fill_PrefersAnAffordableDishNobodyDislikes_WhenTheSeasonalOneIsTooDear()
    {
        var december = new RecipeSeason(SeasonMask.Of([12]), new Dictionary<int, int>());
        RecipeListItem[] recipes = [Recipe("saison-teuer", "kürbis") with { Season = december }, Recipe("günstig", "linse"), Recipe("günstig-ungeliebt", "lachs")];

        Assert.Equal(["günstig", "günstig-ungeliebt"], FillWithin(10, recipes, dear: "saison-teuer", cheap: 5));
    }

    [Fact]
    public void Fill_WithABudget_RatherRepeatsAnIngredient_ThanPlansWhatSomebodyDislikes()
    {
        RecipeListItem[] recipes = [Recipe("reis-1", "reis"), Recipe("reis-2", "reis"), Recipe("teuer", "huhn"), Recipe("ungeliebt", "lachs")];

        var week = FillWithin(12, recipes, dear: "teuer", cheap: 4);

        Assert.Equal(["reis-1", "reis-2"], week.Take(2).Order(StringComparer.Ordinal));
        Assert.Equal("ungeliebt", Assert.Single(week.Skip(2)));
    }

    /// <summary>The week for somebody who does not like salmon: one dear dish, the others cost the same.</summary>
    private static List<string> FillWithin(decimal budget, RecipeListItem[] recipes, string dear, decimal cheap)
    {
        var taste = new WeekFillTaste(Learn([Person(Kim, "lachs")], NoExtras, recipes), NoExtras, Monday, favourites: false);
        var result = WeekFill.Fill(
            recipes, NoExtras, [], Monday, Monday, budget: new WeekFillBudget(budget, 0, (r, _) => r.Id == dear ? 30 : cheap), taste: taste);

        Assert.True(result.StoppedAtBudget);
        return [.. result.Picks.Select(p => p.Recipe.Id)];
    }

    [Fact]
    public void Fill_StopsAtTheBudget_WhenTheDislikedDishIsTooDearToo()
    {
        RecipeListItem[] recipes = [Recipe("teuer", "huhn"), Recipe("auch-teuer", "lachs")];
        var people = new[] { Person(Kim, "lachs") };
        var budget = new WeekFillBudget(10, 0, (_, _) => 30);

        var result = WeekFill.Fill(
            recipes, NoExtras, [], Monday, Monday, budget: budget, taste: new WeekFillTaste(Learn(people, NoExtras, recipes), NoExtras, Monday, favourites: false));

        Assert.Empty(result.Picks);
        Assert.True(result.StoppedAtBudget);
    }

    [Fact]
    public void Fill_IsTheSameForTheSameData()
    {
        var extras = Praise(Kim, "pilz").Concat(Praise(Luca, "lachs")).ToDictionary();

        Assert.Equal(
            Fill(Learn([Person(Kim), Person(Luca)], extras), extras),
            Fill(Learn([Person(Kim), Person(Luca)], extras), extras));
    }

    [Fact]
    public void List_PutsLikedFirstAndDislikedLast_WithinTheSameVerdict()
    {
        RecipeListItem[] recipes =
        [
            .. Recipes.Where(r => MainOf(r) is "pilz" or "lachs" or "linse"),
            Recipe("a-gelb", "pilz", Verdict.Yellow),
        ];
        var extras = Praise(Kim, "pilz").Concat(Praise(Kim, "lachs", stars: 1)).ToDictionary();
        var taste = Learn([Person(Kim)], extras, recipes);

        var plain = new RecipeListView().Apply(recipes, extras, [Person(Kim)]).Select(r => r.Id).ToList();
        var list = new RecipeListView().Apply(recipes, extras, [Person(Kim)], taste: taste).ToList();

        // Without a taste: Green by title, then the Yellow one.
        Assert.Equal([.. recipes.SkipLast(1).Select(r => r.Id).Order(StringComparer.Ordinal), "a-gelb"], plain);
        Assert.Equal(["pilz", "linse", "lachs", "pilz"], [.. list.Select(MainOf).Aggregate(new List<string>(), (runs, m) => { if (runs.LastOrDefault() != m) { runs.Add(m); } return runs; })]);
        // The liked Yellow one stays behind every Green one, also the disliked ones.
        Assert.Equal("a-gelb", list[^1].Id);
    }

    [Fact]
    public void List_SearchRelevanceStaysFirst_AndAChosenOrderStaysAsChosen()
    {
        var extras = Praise(Kim, "pilz");
        var taste = Learn([Person(Kim)], extras);

        var hits = new RecipeListView(Query: "linse-2").Apply(Recipes, extras, [Person(Kim)], taste: taste);
        var byTitle = new RecipeListView(Sort: RecipeSort.Title).Apply(Recipes, extras, [Person(Kim)], taste: taste);

        Assert.Equal("linse-2", hits[0].Id);
        Assert.Equal([.. Recipes.Select(r => r.Id).Order(StringComparer.Ordinal)], byTitle.Select(r => r.Id));
        Assert.False(new RecipeListView(Sort: RecipeSort.Title).FollowsTaste);
        Assert.True(new RecipeListView(Query: "linse").FollowsTaste);
    }
}
