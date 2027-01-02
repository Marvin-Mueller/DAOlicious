using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the JSON-file week plan.</summary>
public sealed class MealPlanStoreTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly TestDataDir _dir = new("dao-plan-");
    private readonly MealPlanStore _store;

    public MealPlanStoreTests()
    {
        _store = new MealPlanStore(new HouseholdFolder(_dir));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Missing_File_IsEmptyPlan() => Assert.Empty(_store.GetAll());

    [Fact]
    public void Add_SameRecipeSameMeal_IsKeptOnce_AndPersists()
    {
        Assert.True(_store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today));
        Assert.True(_store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today));
        Assert.True(_store.Add(Today, MealSlot.Lunch, "gratin", "Gratin", "alle", Today));

        Assert.Equal(2, new MealPlanStore(new HouseholdFolder(_dir)).GetAll().Count);
    }

    [Fact]
    public void Restore_PutsARemovedDishBackAsItWas()
    {
        foreach (var dish in (string[])["gratin", "pasta", "soup"])
        {
            _ = _store.Add(Today, MealSlot.Dinner, dish, dish, "robin", Today);
        }

        var before = _store.GetAll();
        _store.Remove(before[1].Id, Today);
        _store.Remove(before[1].Id, Today); // a repeat keeps the undo
        Assert.Equal(2, _store.GetAll().Count);

        Assert.True(_store.Restore(before[1].Id, Today));
        Assert.True(_store.Restore(before[1].Id, Today)); // a repeat finds it there
        Assert.Equal(before, _store.GetAll());
        Assert.False(_store.Restore("unknown", Today));
    }

    [Fact]
    public void Add_SameDishForAnotherParty_MovesItToThatParty()
    {
        _ = _store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "robin", Today);
        Assert.True(_store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "g-haushalt", Today));

        Assert.Equal("g-haushalt", Assert.Single(_store.GetAll()).AudienceKey);
    }

    [Fact]
    public void Add_FullDay_IsRefused()
    {
        for (var i = 0; i < MealPlan.MaxPerDay; i++)
        {
            Assert.True(_store.Add(Today, MealSlot.Dinner, $"r{i}", "R", "alle", Today));
        }

        Assert.False(_store.Add(Today, MealSlot.Lunch, "more", "R", "alle", Today));
        Assert.True(_store.Add(Today.AddDays(1), MealSlot.Lunch, "more", "R", "alle", Today));
    }

    [Fact]
    public void Remove_And_OldDaysAreDropped()
    {
        _ = _store.Add(Today.AddDays(-MealPlanStore.KeepDays - 1), MealSlot.Dinner, "old", "Old", "alle", Today.AddDays(-40));
        _ = _store.Add(Today, MealSlot.Dinner, "keep", "Keep", "alle", Today);
        var keep = Assert.Single(_store.GetAll(), e => e.RecipeId == "keep");

        _ = _store.Add(Today, MealSlot.Lunch, "other", "Other", "alle", Today);
        Assert.DoesNotContain(_store.GetAll(), e => e.RecipeId == "old");

        _store.Remove(keep.Id, Today);
        Assert.Equal(["other"], _store.GetAll().Select(e => e.RecipeId));
    }

    [Fact]
    public void Move_ThatChangesNothing_KeepsThePlan()
    {
        _ = _store.Add(Today, MealSlot.Dinner, "gratin", "Gratin", "alle", Today);
        var id = Assert.Single(_store.GetAll()).Id;

        Assert.Equal(PlanMoveResult.NotFound, _store.Move("gone", Today, MealSlot.Lunch, Today).Result);
        Assert.Equal(PlanMoveResult.Moved, _store.Move(id, Today, MealSlot.Dinner, Today).Result);

        _ = Assert.Single(_store.GetAll());
    }
}

/// <summary>Integration tests: plan a recipe for today's people, see the week, shop the week.</summary>
public sealed partial class MealPlanEndpointsTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-plan-int-");
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _people;
    private readonly ShoppingListStore _list;
    private readonly MealPlanStore _plan;
    private readonly PantryStore _pantry;
    private readonly PlanFactory _factory;
    private readonly HttpClient _client;
    private readonly PersonProfile _robin;
    private readonly NoonClock _clock = new(AudienceZone.Find(null));
    private readonly DateOnly _today;

    public MealPlanEndpointsTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _plan = new MealPlanStore(new HouseholdFolder(_dir));
        _pantry = new PantryStore(new HouseholdFolder(_dir));
        _query.Setup("gratin", new RecipeDetail(
            "gratin", "Kartoffelgratin", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting"), new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High",
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne")],
            []));
        _today = _clock.Today;
        _factory = new PlanFactory(_query, _people, _list, _plan, _pantry, _clock);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> PostAsync(string page, string action, Dictionary<string, string> fields) =>
        _client.PostFormAsync(page, action, fields);

    private Task<HttpResponseMessage> PlanAsync(DateOnly day, string meal = "Dinner") =>
        PostAsync("/recipe/gratin", "/week/plan", new() { ["recipeId"] = "gratin", ["day"] = Iso(day), ["meal"] = meal });

    [Fact]
    public async Task Plan_StoresTodaysParty_AndShowsNotice()
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));

        var resp = await PlanAsync(_today);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"/recipe/gratin?planned={Iso(_today)}", resp.Headers.Location?.OriginalString);
        var entry = Assert.Single(_plan.GetAll());
        Assert.Equal(_robin.Id, entry.AudienceKey);
        Assert.Equal(MealSlot.Dinner, entry.Meal);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
        Assert.Contains("Geplant für heute, passend für Robin.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Plan_OnAFullDay_SaysSo_AndLeadsToThatWeek()
    {
        var full = _today.AddDays(9);
        for (var i = 0; i < MealPlan.MaxPerDay; i++)
        {
            _ = _plan.Add(full, MealSlot.Lunch, $"r{i}", $"R{i}", "alle", _today);
        }

        var resp = await PlanAsync(full);

        Assert.Equal($"/recipe/gratin?day-full={Iso(full)}", resp.Headers.Location?.OriginalString);
        Assert.Equal(MealPlan.MaxPerDay, _plan.GetAll().Count);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
        Assert.Contains("An diesem Tag ist schon viel geplant.", page, StringComparison.Ordinal);
        Assert.Contains($"class=\"btn\" href=\"{MealPlanEndpoints.WeekUrl(full)}\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Plan_CountsAsUse_ThoughItAnswersWithA302()
    {
        var usage = _factory.Services.GetRequiredService<UsageCounters>();
        long Plans()
        {
            return usage.Months().SelectMany(m => m.Counts).Where(c => c.Key == "POST /week/plan").Sum(c => c.Count);
        }
        var before = Plans();

        var resp = await PlanAsync(_today);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(before + 1, Plans());
    }

    [Fact]
    public async Task Plan_RefusesPastDays_AndUnknownMeals()
    {
        _ = await PlanAsync(_today.AddDays(-1));
        _ = await PlanAsync(_today, meal: "7");
        _ = await PlanAsync(_today.AddDays(MealPlanEndpoints.DaysAhead + 1));

        Assert.Empty(_plan.GetAll());
    }

    [Fact]
    public async Task WeekPage_ShowsMealWithVerdictForItsParty()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/week", UriKind.Relative)));

        Assert.Contains("Kartoffelgratin", page, StringComparison.Ordinal);
        Assert.Contains("Abendessen", page, StringComparison.Ordinal);
        Assert.Contains("Robin", page, StringComparison.Ordinal);
        Assert.Contains("Woche auf die Einkaufsliste", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeekToShopping_SwapsPerParty_AndAddsUpRepeatedRecipes()
    {
        // Same recipe twice: once for Robin (lactose), once for Luca (default settings).
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Lunch, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);

        var resp = await PostAsync("/week", "/week/shopping", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/shopping", resp.Headers.Location?.OriginalString);
        var lines = ShoppingList.Merge(_list.GetAll());
        Assert.Contains(lines, l => l.Name == "Kartoffeln" && l.Quantity == "1600 g");
        Assert.Contains(lines, l => l.Name == "Laktosefreie Sahne" && l.Quantity == "400 ml");
    }

    [Fact]
    public async Task ShoppingNextWeek_KeepsThisWeeksAmounts_AndReplacesItsOwnAndSingleEntries()
    {
        var nextWeek = MealPlan.WeekStart(_today).AddDays(7);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _ = _plan.Add(nextWeek, MealSlot.Dinner, "gratin", "Kartoffelgratin", ProfileStore.DefaultId, _today);
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });

        _ = await PostAsync("/week", "/week/shopping", new() { [MealPlanEndpoints.WeekParam] = Iso(_today) });
        _ = await PostAsync("/week", "/week/shopping", new() { [MealPlanEndpoints.WeekParam] = Iso(nextWeek) });
        _ = await PostAsync("/week", "/week/shopping", new() { [MealPlanEndpoints.WeekParam] = Iso(nextWeek) });

        // The single add was taken over by this week; each week counts once, however often it is sent.
        var potatoes = Assert.Single(ShoppingList.Merge(_list.GetAll()), l => l.Name == "Kartoffeln");
        Assert.Equal("1600 g", potatoes.Quantity);
    }

    [Fact]
    public async Task PickFromWeek_PresetsDay_AndReturnsToWeek()
    {
        var day = _today.AddDays(1);
        var pick = await _client.GetAsync(new Uri($"/week/choose?day={Iso(day)}&meal=Lunch", UriKind.Relative));
        Assert.Equal("/recipes", pick.Headers.Location?.OriginalString);
        var cookie = pick.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(MealPlanEndpoints.PickCookie, StringComparison.Ordinal));
        _client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);

        var home = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/recipes", UriKind.Relative)));
        Assert.Contains("Wähle ein Rezept für morgen (Mittagessen).", home, StringComparison.Ordinal);

        var resp = await PlanAsync(day, meal: "Lunch");

        Assert.Equal(MealPlanEndpoints.WeekUrl(day), resp.Headers.Location?.OriginalString);
        Assert.Equal(MealSlot.Lunch, Assert.Single(_plan.GetAll()).Meal);
    }

    [Fact]
    public async Task FillWeek_ByDice_PlansOneEvening()
    {
        _query.Items.AddRange(Enumerable.Range(0, 10).Select(i =>
            new RecipeListItem($"r{i}", $"Rezept {i}", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"])));
        var week = MealPlanEndpoints.WeekUrl(_today);

        var resp = await PostAsync(week, "/week/fill", new()
        {
            [MealPlanEndpoints.WeekParam] = Iso(MealPlan.WeekStart(_today)),
            [MealPlanEndpoints.ModeParam] = WeekFillMode.DiceValue,
            [WeekFillMode.RollField] = "4711",
        });

        Assert.Equal($"{week}&filled=1", resp.Headers.Location?.OriginalString);
        Assert.Equal((_today, MealSlot.Dinner), (Assert.Single(_plan.GetAll()).Day, _plan.GetAll()[0].Meal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FillWeek_LeavesOutWhatSomebodyDislikes_WhileThereIsMore(bool byDice)
    {
        _ = _people.Save(_robin.Id, "Robin", _robin.Settings, ["Kürbis"]);
        _query.Items.AddRange(Enumerable.Range(0, 14).Select(i => new RecipeListItem(
            $"r{i}", $"Rezept {i}", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"], CanonicalNames: [i % 2 == 0 ? "kürbis" : "reis"])));
        var week = MealPlanEndpoints.WeekUrl(_today);
        Dictionary<string, string> fields = new() { [MealPlanEndpoints.WeekParam] = Iso(MealPlan.WeekStart(_today)) };
        if (byDice)
        {
            fields[MealPlanEndpoints.ModeParam] = WeekFillMode.DiceValue;
            fields[WeekFillMode.RollField] = "4711";
        }

        _ = await PostAsync(week, "/week/fill", fields);

        Assert.NotEmpty(_plan.GetAll());
        Assert.All(_plan.GetAll(), m => Assert.Equal(1, int.Parse(m.RecipeId[1..], CultureInfo.InvariantCulture) % 2));
    }

    [Fact]
    public async Task FillWeek_PlansGreenDinners_ForTodaysParty()
    {
        _query.Items.AddRange(Enumerable.Range(0, 10).Select(i =>
            new RecipeListItem($"r{i}", $"Rezept {i}", "manual", Verdict.Green, false, [], Tags: ["hauptgericht"])));
        _query.Items.Add(new RecipeListItem("gelb", "Gelb", "manual", Verdict.Yellow, false, [], Tags: ["hauptgericht"]));
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));
        var week = MealPlanEndpoints.WeekUrl(_today);
        Assert.Contains("action=\"/week/fill\"", await _client.GetStringAsync(new Uri(week, UriKind.Relative)), StringComparison.Ordinal);

        var resp = await PostAsync(week, "/week/fill", new() { [MealPlanEndpoints.WeekParam] = Iso(MealPlan.WeekStart(_today)) });

        var open = MealPlan.Days(MealPlan.WeekStart(_today)).Count(d => d >= _today);
        Assert.Equal($"{week}&filled={open}", resp.Headers.Location?.OriginalString);
        var planned = _plan.GetAll();
        Assert.Equal(open, planned.Count);
        Assert.All(planned, m => Assert.Equal((MealSlot.Dinner, _robin.Id), (m.Meal, m.AudienceKey)));
        Assert.DoesNotContain(planned, m => m.RecipeId == "gelb");
        Assert.Equal(open, planned.Select(m => m.Day).Distinct().Count());

        // Everything filled: the button is gone, the notice counts the dinners.
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
        Assert.DoesNotContain("action=\"/week/fill\"", page, StringComparison.Ordinal);
        Assert.Contains($"{open} Abendessen eingeplant.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Move_GoesToTheNewWeek_AndFreshLinesFollow()
    {
        var day = _today.AddDays(1);
        var target = _today.AddDays(8);
        _ = _plan.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var id = Assert.Single(_plan.GetAll()).Id;
        _list.SetRecipe("gratin", [
            new ShoppingEntry("e1", "Lachs", 200, "g", null, [], false, "gratin", "Kartoffelgratin", false, FreshOn: day),
            new ShoppingEntry("e2", "Kartoffeln", 800, "g", null, [], false, "gratin", "Kartoffelgratin", false)]);
        var week = MealPlanEndpoints.WeekUrl(day);
        Assert.Contains("action=\"/week/move\"", await _client.GetStringAsync(new Uri(week, UriKind.Relative)), StringComparison.Ordinal);

        var resp = await MoveAsync(week, id, target, "Lunch", day);

        Assert.Equal($"{MealPlanEndpoints.WeekUrl(target)}&moved={Iso(target)}", resp.Headers.Location?.OriginalString);
        var moved = Assert.Single(_plan.GetAll());
        Assert.Equal((target, MealSlot.Lunch, _robin.Id), (moved.Day, moved.Meal, moved.AudienceKey));
        Assert.Equal(target, Assert.Single(_list.GetAll(), e => e.Name == "Lachs").FreshOn);
        Assert.Null(Assert.Single(_list.GetAll(), e => e.Name == "Kartoffeln").FreshOn);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(resp.Headers.Location));
        Assert.Contains("Verschoben auf", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Move_RefusesPastDays_AndFullDays()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var id = Assert.Single(_plan.GetAll()).Id;
        var full = _today.AddDays(2);
        for (var i = 0; i < MealPlan.MaxPerDay; i++)
        {
            _ = _plan.Add(full, MealSlot.Lunch, $"r{i}", $"R{i}", "alle", _today);
        }

        var past = await MoveAsync("/week", id, _today.AddDays(-1), "Dinner", _today);
        var refused = await MoveAsync("/week", id, full, "Dinner", _today);

        Assert.Equal(MealPlanEndpoints.WeekUrl(_today), past.Headers.Location?.OriginalString);
        Assert.EndsWith("&moved=voll", refused.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(_today, Assert.Single(_plan.GetAll(), m => m.Id == id).Day);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(refused.Headers.Location));
        Assert.Contains("An diesem Tag ist schon viel geplant.", page, StringComparison.Ordinal);
    }

    private Task<HttpResponseMessage> MoveAsync(string page, string id, DateOnly day, string meal, DateOnly week) =>
        PostAsync(page, "/week/move", new()
        {
            ["id"] = id,
            ["day"] = Iso(day),
            ["meal"] = meal,
            [MealPlanEndpoints.WeekParam] = Iso(week),
        });

    /// <summary>Runs on from noon of the real day: a test that starts just before midnight must not end on another day than it planned for.</summary>
    private sealed class NoonClock : TimeProvider
    {
        private readonly TimeSpan _ahead;

        public NoonClock(TimeZoneInfo zone)
        {
            var now = DateTimeOffset.UtcNow;
            Today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
            _ahead = TimeZoneInfo.ConvertTimeToUtc(Today.ToDateTime(new TimeOnly(12, 0)), zone) - now.UtcDateTime;
        }

        public DateOnly Today { get; }

        /// <summary>How much later than noon it is.</summary>
        public TimeSpan Later { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _ahead + Later;
    }

    private sealed class PlanFactory(IRecipeQuery query, ProfileStore people, ShoppingListStore list, MealPlanStore plan, PantryStore pantry, TimeProvider clock)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));
            // Household files the tests do not replace (budget, prices) go to the test folder, not the repo's data/.
            _ = builder.UseSetting("Daolicious:ProfilesPath", people.FilePath);

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<MealPlanStore>();
                _ = services.RemoveAll<PantryStore>();
                _ = services.RemoveAll<TimeProvider>();
                _ = services.AddSingleton(clock);
                _ = services.AddSingleton(query);
                _ = services.AddSingleton(people);
                _ = services.AddSingleton(new GroupStore(Path.Combine(Path.GetDirectoryName(people.FilePath)!, "groups.json")));
                _ = services.AddSingleton(list);
                _ = services.AddSingleton(plan);
                _ = services.AddSingleton(pantry);
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
