using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The native app's week plan (18c-4h), rendered with nothing but what the app registers.</summary>
public sealed class AppWeekPlanTests
{
    /// <summary>A Wednesday: two days of the week are over.</summary>
    private static readonly DateOnly Today = new(2026, 12, 23);
    private static readonly DateOnly Monday = MealPlan.WeekStart(Today);

    private static readonly PersonProfile Alex = new("alex", "Alex", new IntoleranceSettings(HistamineActive: true, LactoseActive: false, AssumeFresh: true));
    private static readonly PersonProfile Kim = new("kim", "Kim", new IntoleranceSettings(HistamineActive: false, LactoseActive: false, AssumeFresh: true));

    private static readonly RecipeDetail Soup = new("soup", "Karottensuppe", "", Verdict.Green, HasUnfixableCore: false,
        [new RecipeIngredientDto("500 g Karotten", "karotte", 500, "g", "Defining")], [], []);

    private static PlannedMeal Meal(string id, DateOnly day, string party = "alex,kim", string recipe = "soup", MealSlot meal = MealSlot.Dinner) =>
        new(id, day, meal, recipe, "Alter Titel", party);

    [Fact]
    public async Task TheWeek_OpensAtToday_AndEveryFreeEveningAsksForDinner()
    {
        var html = await WeekAsync([Meal("m1", Monday), Meal("m2", Today)]);

        AssertInOrder(html, "2 Tage vorbei", "Montag, 21.", "Mittwoch, 23.", "Donnerstag, 24.");
        // Thursday to Sunday; a day that is over cannot be planned.
        Assert.Equal(4, Count(html, "class=\"plan-day__dinner\""));
        Assert.Contains("href=\"/week/choose?day=2026-12-24&meal=Dinner\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/week/choose?day=2026-12-23&meal=Lunch\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/week/meal/m2\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/soup\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("action=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("popovertarget", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnotherWeek_FoldsNothing_AndLeadsBackToThisOne()
    {
        var html = await WeekAsync([Meal("m1", Monday.AddDays(-7))], Monday.AddDays(-7));

        Assert.DoesNotContain("plan-past", html, StringComparison.Ordinal);
        Assert.Contains("Karottensuppe", html, StringComparison.Ordinal);
        Assert.Contains("Zu dieser Woche", html, StringComparison.Ordinal);
        Assert.DoesNotContain("plan-day__dinner", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFullDay_TakesNoMore() =>
        Assert.DoesNotContain("day=2026-12-23", await WeekAsync(
            [.. Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"m{i}", Today, recipe: $"r{i}", meal: MealSlot.Lunch))]), StringComparison.Ordinal);

    [Fact]
    public async Task ADishWithoutItsRecipe_IsOnlyCalledDeleted_WhenTheRecipesAreThere()
    {
        Assert.Contains("Rezept gelöscht", await WeekAsync([Meal("m1", Today, recipe: "weg")]), StringComparison.Ordinal);
        var waiting = await WeekAsync([Meal("m1", Today, recipe: "weg")], recipesMissing: true);
        Assert.Contains("Alter Titel", waiting, StringComparison.Ordinal);
        Assert.DoesNotContain("Rezept gelöscht", waiting, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhoEats_StandsBesideTheDay_AndAtTheDishOnlyWhenTheyDiffer()
    {
        Assert.DoesNotContain("plan-meal__party", await WeekAsync([Meal("m1", Today)]), StringComparison.Ordinal);
        Assert.Equal(2, Count(await WeekAsync([Meal("m1", Today, "alex", meal: MealSlot.Lunch), Meal("m2", Today, "kim")]), "class=\"plan-meal__party\""));
    }

    [Fact]
    public void LeftoverHints_OnlyShowForAPartyThatWatchesHistamine()
    {
        Assert.All(For("alex"), m => Assert.NotNull(m.Leftover));
        Assert.All(For("kim"), m => Assert.Null(m.Leftover));

        static IReadOnlyList<ShownMeal> For(string party)
        {
            return Shown([Meal("m1", Today, party), Meal("m2", Today.AddDays(1), party)], Monday);
        }
    }

    [Theory]
    [InlineData(true, "Noch nicht abgeglichen")]
    [InlineData(false, "Mittwoch")]
    public async Task ChangesOnTheWay_AreMentioned_WhileTheServerIsOutOfReach(bool unsent, string said)
    {
        var html = await WeekAsync([], unsent: unsent, trouble: SyncTrouble.Offline);
        Assert.Contains(said, html, StringComparison.Ordinal);
        Assert.Equal(unsent, html.Contains("class=\"notice", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RefusedDishes_AreNamed() =>
        AssertInOrder(await WeekAsync([], refused: ["Reis"]), "Nicht alles wurde übernommen", "Reis", "Der Tag ist voll oder vorbei");

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    public async Task TheDishSheet_OffersCookedOnlyWhereItCounts(bool? cooked, bool offered, bool done)
    {
        var html = await RenderAsync<PlanMealSheet>(MealSheet(Meal("m1", Today), cooked));

        AssertInOrder(html, "Karottensuppe", "Verschieben", "Entfernen");
        Assert.Equal(offered, html.Contains("Gekocht: Karottensuppe", StringComparison.Ordinal));
        Assert.Equal(done, html.Contains("Im Tagebuch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADishThatIsOver_CanOnlyBeRemoved()
    {
        var html = await RenderAsync<PlanMealSheet>(MealSheet(Meal("m1", Monday), cooked: null));

        Assert.DoesNotContain("Verschieben", html, StringComparison.Ordinal);
        Assert.Contains("Entfernen", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Planning_StartsAtTheDayAskedFor_AndSaysWhenItIsFull()
    {
        var tomorrow = await For(Today.AddDays(1));
        Assert.Contains("<option value=\"2026-12-24\" selected", tomorrow, StringComparison.Ordinal);
        Assert.Contains("Kim", tomorrow, StringComparison.Ordinal);
        var today = await For(Monday);
        Assert.Contains("<option value=\"2026-12-23\" selected", today, StringComparison.Ordinal);
        Assert.Contains("Alex", today, StringComparison.Ordinal);
        var full = await For(null, [.. Enumerable.Range(0, MealPlan.MaxPerDay).Select(i => Meal($"m{i}", Today, recipe: $"r{i}"))]);
        AssertInOrder(full, "An diesem Tag ist schon viel geplant", "disabled");

        static Task<string> For(DateOnly? day, params PlannedMeal[] plan)
        {
            return RenderAsync<PlanRecipeSheet>(new()
            {
                [nameof(PlanRecipeSheet.RecipeId)] = "soup",
                [nameof(PlanRecipeSheet.Title)] = "Karottensuppe",
                // Tomorrow is for Kim: the pill follows the day.
                [nameof(PlanRecipeSheet.PartyFor)] = (DateOnly d) => Party(d == Today.AddDays(1) ? "kim" : "alex"),
                [nameof(PlanRecipeSheet.Today)] = Today,
                [nameof(PlanRecipeSheet.Plan)] = plan,
                [nameof(PlanRecipeSheet.Day)] = day,
            });
        }
    }

    private static Dictionary<string, object?> MealSheet(PlannedMeal meal, bool? cooked) => new()
    {
        [nameof(PlanMealSheet.Meal)] = meal,
        [nameof(PlanMealSheet.Title)] = "Karottensuppe",
        [nameof(PlanMealSheet.Today)] = Today,
        [nameof(PlanMealSheet.Plan)] = new[] { meal },
        [nameof(PlanMealSheet.Cooked)] = cooked,
    };

    private static PartySelection Party(string key) => PartySelection.Resolve(key, null, [Alex, Kim], []);

    private static IReadOnlyList<ShownMeal> Shown(IReadOnlyList<PlannedMeal> plan, DateOnly week) =>
        ShownMeal.Week(plan, week, key => MealParty.Of(Party(key)), id => id == Soup.Id ? Soup : null);

    private static Task<string> WeekAsync(
        IReadOnlyList<PlannedMeal> plan, DateOnly? week = null, bool recipesMissing = false, bool unsent = false, SyncTrouble? trouble = null,
        IReadOnlyList<string>? refused = null) => RenderAsync<PlanWeek>(new()
        {
            [nameof(PlanWeek.Meals)] = Shown(plan, week ?? Monday),
            [nameof(PlanWeek.WeekStart)] = week ?? Monday,
            [nameof(PlanWeek.Address)] = "/week",
            [nameof(PlanWeek.Today)] = Today,
            [nameof(PlanWeek.ShowEaters)] = true,
            [nameof(PlanWeek.RecipesMissing)] = recipesMissing,
            [nameof(PlanWeek.Unsent)] = unsent,
            [nameof(PlanWeek.Trouble)] = trouble,
            [nameof(PlanWeek.Refused)] = refused,
        });

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddSingleton(Texts.For(UiLanguage.German)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private static int Count(string html, string part) => html.Split(part).Length - 1;

    private static void AssertInOrder(string html, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var at = html.IndexOf(part, from, StringComparison.Ordinal);
            Assert.True(at >= 0, $"\"{part}\" is missing after position {from}.");
            from = at + part.Length;
        }
    }
}
