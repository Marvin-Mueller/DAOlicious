using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>What is left of a dish depends on the hour: these tests set the clock, one o'clock on a Sunday.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private const string CookButton = "data-testid=\"today-cook\"";

    private static readonly DateOnly ClockDay = new(2026, 12, 6);

    /// <summary>The app on its own clock, seen by Robin, with a gratin that has steps to cook.</summary>
    private sealed class ClockedApp : IDisposable
    {
        private readonly WebApplicationFactory<Program> _app;
        private readonly HttpClient _client;

        public ClockedApp(ShoppingEndpointsTests tests)
        {
            tests._query.Setup("gratin", tests._query.GetById("gratin")! with { Instructions = ["Alles backen."] });
            _app = tests._factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Clock)));
            _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            _client.DefaultRequestHeaders.Add("Cookie", $"{Profiles.AudienceResolver.CookieName}={tests._robin.Id}");
        }

        public ManualTimeProvider Clock { get; } = new();

        public async Task<string> TodayAsync() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/", UriKind.Relative)));

        public async Task PostAsync(string path, params KeyValuePair<string, string>[] fields)
        {
            using var resp = await _client.PostFormAsync("/recipe/gratin", path, fields);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }

        public void Dispose()
        {
            _client.Dispose();
            _app.Dispose();
        }
    }

    private void PlanGratin(MealSlot meal) => _ = MealPlans.Add(ClockDay, meal, "gratin", "Kartoffelgratin", _robin.Id, ClockDay);

    [Fact]
    public async Task Left_OfADishPlannedTwiceThatDay_MarksTheMealItWasCookedFor()
    {
        PlanGratin(MealSlot.Lunch);
        PlanGratin(MealSlot.Dinner);
        using var app = new ClockedApp(this);

        await app.PostAsync(CookFinish.Path, new("recipeId", "gratin"), new(CookLeftovers.Field, "2"));

        Assert.Equal(MealSlot.Lunch, Assert.Single(MealPlans.GetAll(), m => m.Cooked).Meal);

        // Once lunch is over, dinner leads the card and is still to cook.
        app.Clock.Advance(TimeSpan.FromHours(3));
        Assert.Contains(CookButton, await app.TodayAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Left_OfAPlannedDish_IsAskedOnceUnderIt_WhetherItLeadsTheCardOrNot(bool leads)
    {
        if (!leads)
        {
            _ = MealPlans.Add(ClockDay, MealSlot.Dinner, "salad", "Gurkensalat", _robin.Id, ClockDay);
        }
        PlanGratin(MealSlot.Dinner);
        using var app = new ClockedApp(this);
        Assert.Equal(leads, (await app.TodayAsync()).Contains(CookButton, StringComparison.Ordinal));
        await app.PostAsync(CookFinish.Path, new KeyValuePair<string, string>("recipeId", "gratin"));

        var today = await app.TodayAsync();
        Assert.DoesNotContain(CookButton, today, StringComparison.Ordinal);
        var list = today.Split("today-card__list");
        Assert.Equal(leads ? 1 : 2, list.Length);
        Assert.Contains("Portionen übrig?", list[^1], StringComparison.Ordinal);
        Assert.Equal(2, today.Split("data-testid=\"today-left\"").Length);
    }

    [Fact]
    public async Task Today_ARestOfYesterday_IsNotOfferedToCook()
    {
        PlanGratin(MealSlot.Dinner);
        using var app = new ClockedApp(this);
        Assert.Contains(CookButton, await app.TodayAsync(), StringComparison.Ordinal);
        await app.PostAsync(CookFinish.Path, new("recipeId", "gratin"), new(CookLeftovers.Field, "2"));

        app.Clock.Advance(TimeSpan.FromHours(21));

        var today = await app.TodayAsync();
        Assert.Contains("today-card__lead", today, StringComparison.Ordinal);
        Assert.DoesNotContain(CookButton, today, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Today_ADishCookedAtNoonForTheEvening_IsNotOfferedAgain()
    {
        PlanGratin(MealSlot.Dinner);
        using var app = new ClockedApp(this);
        await app.PostAsync(CookFinish.Path, new KeyValuePair<string, string>("recipeId", "gratin"));

        app.Clock.Advance(TimeSpan.FromHours(7));

        Assert.DoesNotContain(CookButton, await app.TodayAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_SaidTheNextEvening_IsNotPlannedForALunchThatIsOver()
    {
        using var app = new ClockedApp(this);
        await app.PostAsync(CookFinish.Path, new KeyValuePair<string, string>("recipeId", "gratin"));
        var id = Assert.Single(new CookedStore(new Household.HouseholdFolder(_dir)).All(app.Clock.GetUtcNow())).Id;

        app.Clock.Advance(TimeSpan.FromHours(31));
        await app.PostAsync(CookLeftovers.Path, new("id", id), new(CookLeftovers.Field, "2"));

        var rest = Assert.Single(MealPlans.GetAll(), m => m.CookedIn is not null);
        Assert.Equal((ClockDay.AddDays(1), MealSlot.Dinner), (rest.Day, rest.Meal));
    }
}
