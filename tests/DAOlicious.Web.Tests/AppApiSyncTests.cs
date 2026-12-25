using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Household;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The app API's household data with writes: shopping list, week plan and
/// diary, each sync safe to send twice, and only the diaries the account may see.
/// </summary>
public sealed class AppApiSyncTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly TestDataDir _dir = new("dao-appsync-");
    private readonly FakeRecipeQuery _query = new();

    public AppApiSyncTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _query.Setup("chefkoch-1", TestData.MakeDetail("chefkoch-1", Verdict.Green, []));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public async Task SyncRoutesNeedAValidAppToken()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var route in new[] { "/shopping-list", "/week-plan", "/diary" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, route, null, "daoapp_falsch")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Post, route + "/sync", new { }, null)).StatusCode);
        }
    }

    [Fact]
    public async Task ShoppingSyncAddsOwnLinesOnceAndSetsExplicitStates()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = SignedInDevice(factory, profileId: null);

        var sync = new AppShoppingSyncRequest([], [new AppShoppingOwn("phone-0001", "Hafermilch", "drinks")]);
        var first = await ReadAsync<AppShoppingListResponse>(await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", sync, token));
        var line = Assert.Single(first.Lines);
        Assert.Equal("Hafermilch", line.Name);
        Assert.False(line.Done);

        // The outbox sends the tick, then (flaky connection) everything again: still one line, still ticked.
        var tick = new AppShoppingSyncRequest([new AppShoppingTick(line.Key, true)], sync.Own);
        _ = await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", tick, token);
        var replayed = await ReadAsync<AppShoppingListResponse>(await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", tick, token));
        Assert.True(Assert.Single(replayed.Lines).Done);
        Assert.Equal("Alex", factory.Services.GetRequiredService<HouseholdRegistry>().Home.ShoppingList.GetAll().Single().AddedBy);

        var read = await ReadAsync<AppShoppingListResponse>(await SendAsync(client, HttpMethod.Get, "/shopping-list", null, token));
        Assert.Equal(replayed.Version, read.Version);

        // "Immer im Haus" from the outbox: explicit state, safe to send twice.
        var staple = new AppShoppingSyncRequest([], [], [new AppShoppingStaple("Hafermilch", "drinks", true)]);
        _ = await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", staple, token);
        _ = await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", staple, token);
        Assert.Equal("Hafermilch", Assert.Single(factory.Services.GetRequiredService<HouseholdRegistry>().Home.Staples.All()).Name);

        var tooMany = new AppShoppingSyncRequest([.. Enumerable.Repeat(new AppShoppingTick("x", true), 501)], []);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/shopping-list/sync", tooMany, token)).StatusCode);
    }

    [Fact]
    public async Task WeekPlanSyncAppliesChangesInOrderAndReportsRejectedOnes()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = SignedInDevice(factory, profileId: null);
        var plan = await ReadAsync<AppWeekPlanResponse>(await SendAsync(client, HttpMethod.Get, "/week-plan", null, token));
        Assert.Empty(plan.Meals);
        var tomorrow = plan.Today.AddDays(1);

        var changes = new AppPlanSyncRequest(
        [
            new AppPlanChange(AppPlanChangeKind.Plan, Day: tomorrow, Meal: MealSlot.Dinner, RecipeId: "chefkoch-1", Party: "alle"),
            new AppPlanChange(AppPlanChangeKind.Plan, Day: plan.Today.AddDays(-1), Meal: MealSlot.Dinner, RecipeId: "chefkoch-1"),
            new AppPlanChange(AppPlanChangeKind.Plan, Day: tomorrow, Meal: MealSlot.Lunch, RecipeId: "unbekannt"),
            new AppPlanChange(AppPlanChangeKind.Plan, Day: plan.LastDay.AddDays(1), Meal: MealSlot.Lunch, RecipeId: "chefkoch-1"),
        ]);
        var synced = await ReadAsync<AppPlanSyncResponse>(await SendAsync(client, HttpMethod.Post, "/week-plan/sync", changes, token));
        Assert.Equal([1, 2, 3], synced.Rejected);
        var meal = Assert.Single(synced.Plan.Meals);
        Assert.Equal((tomorrow, MealSlot.Dinner, "alle"), (meal.Day, meal.Meal, meal.AudienceKey));

        // Sent twice: still one meal. Then leftovers and remove, also twice.
        _ = await SendAsync(client, HttpMethod.Post, "/week-plan/sync", changes, token);
        var follow = new AppPlanSyncRequest(
        [
            new AppPlanChange(AppPlanChangeKind.Leftovers, meal.Id, Leftovers: true),
            new AppPlanChange(AppPlanChangeKind.Remove, meal.Id),
        ]);
        _ = await SendAsync(client, HttpMethod.Post, "/week-plan/sync", follow, token);
        var removed = await ReadAsync<AppPlanSyncResponse>(await SendAsync(client, HttpMethod.Post, "/week-plan/sync", follow, token));
        Assert.Empty(removed.Plan.Meals);
        Assert.Empty(removed.Rejected);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/week-plan/sync", new { }, token)).StatusCode);
    }

    [Fact]
    public async Task WeekPlanSyncMovesADishOnce_AndRefusesAFullOrImpossibleDay()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = SignedInDevice(factory, profileId: null);
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = (await ReadAsync<AppWeekPlanResponse>(await SendAsync(client, HttpMethod.Get, "/week-plan", null, token))).Today;
        var planned = await SyncPlanAsync(new AppPlanChange(AppPlanChangeKind.Plan, Day: today, Meal: MealSlot.Dinner, RecipeId: "chefkoch-1", Party: "alle"));
        var id = Assert.Single(planned.Plan.Meals).Id;
        for (var i = 0; i < MealPlan.MaxPerDay; i++)
        {
            _ = home.MealPlan.Add(today.AddDays(2), MealSlot.Lunch, $"r{i}", $"Gericht {i}", "alle", today);
        }

        var move = new AppPlanChange(AppPlanChangeKind.Move, id, today.AddDays(1), MealSlot.Lunch);
        _ = await SyncPlanAsync(move);
        var synced = await SyncPlanAsync(
            move,
            move with { Id = "weg" },
            move with { Day = today.AddDays(2) },
            move with { Day = today.AddDays(-1) },
            move with { Day = today.AddDays(PlanDays.Ahead + 1) },
            move with { Meal = (MealSlot)99 },
            move with { Meal = null },
            move with { Id = "" });

        Assert.Equal([2, 3, 4, 5, 6, 7], synced.Rejected);
        var meal = Assert.Single(synced.Plan.Meals, m => m.Id == id);
        Assert.Equal((today.AddDays(1), MealSlot.Lunch, "alle"), (meal.Day, meal.Meal, meal.AudienceKey));

        async Task<AppPlanSyncResponse> SyncPlanAsync(params AppPlanChange[] changes)
        {
            return await ReadAsync<AppPlanSyncResponse>(await SendAsync(client, HttpMethod.Post, "/week-plan/sync", new AppPlanSyncRequest(changes), token));
        }
    }

    [Fact]
    public async Task DiarySyncWritesOnlyVisibleDiariesAndEachEntryOnce()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var people = factory.Services.GetRequiredService<HouseholdRegistry>().Home.People;
        var me = people.Save(null, "Alex", IntoleranceSettings.Default);
        var other = people.Save(null, "Robin", IntoleranceSettings.Default);
        var token = SignedInDevice(factory, me.Id);
        // Robin has an account of their own: their diary is private to it (ADR 0025).
        Assert.True(factory.Services.GetRequiredService<AccountStore>().TryCreate(
            new Account { Id = "a2", Name = "Robin", ProfileId = other.Id, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));

        var at = DateTimeOffset.UtcNow.AddHours(-2);
        var sync = new AppDiarySyncRequest(
        [
            new AppDiaryAdd("meal-0001", me.Id, at, DiaryKind.Meal, RecipeId: "chefkoch-1", Note: "lecker"),
            new AppDiaryAdd("pain-0001", me.Id, at.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2),
            new AppDiaryAdd("meal-0002", other.Id, at, DiaryKind.Meal, Text: "Brot"),
            new AppDiaryAdd("kurz", me.Id, at, DiaryKind.Meal, Text: "Brot"),
            new AppDiaryAdd("phase-0001", me.Id, at, DiaryKind.Phase),
        ], []);
        _ = await SendAsync(client, HttpMethod.Post, "/diary/sync", sync, token);
        var diary = await ReadAsync<AppDiaryResponse>(await SendAsync(client, HttpMethod.Post, "/diary/sync", sync, token));

        Assert.DoesNotContain(diary.People, p => p.Id == other.Id);
        Assert.Equal(me.Id, diary.People[0].Id);
        Assert.Equal(["a-pain-0001", "a-meal-0001"], diary.Entries.Select(e => e.Id));
        var meal = diary.Entries[1];
        Assert.Equal("chefkoch-1", meal.RecipeId);
        Assert.Equal("lecker", meal.Note);
        Assert.Empty(factory.Services.GetRequiredService<HouseholdRegistry>().Home.Diary.For(other.Id));

        var removed = await ReadAsync<AppDiaryResponse>(
            await SendAsync(client, HttpMethod.Post, "/diary/sync", new AppDiarySyncRequest([], ["a-meal-0001"]), token));
        Assert.Equal("a-pain-0001", Assert.Single(removed.Entries).Id);
    }

    [Fact]
    public async Task DiarySync_OnlyNewComplaintsThatStay_DoubtAnAllGood()
    {
        await using var factory = new SyncFactory(_dir, _query);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var me = home.People.Save(null, "Alex", IntoleranceSettings.Default);
        var token = SignedInDevice(factory, me.Id);
        var at = DateTimeOffset.UtcNow.AddHours(-2);
        var pain = new AppDiaryAdd("pain-0001", me.Id, at.AddHours(1), DiaryKind.Complaint, Complaints: Complaints.Stomach, Strength: 1);
        void AllGood()
        {
            _ = home.Extras.SetTried("gratin", me.Id, tolerated: true, null, DateOnly.FromDateTime(at.Date), at);
        }

        AllGood();
        _ = await SendAsync(client, HttpMethod.Post, "/diary/sync", new AppDiarySyncRequest([pain], ["a-pain-0001"]), token);
        Assert.False(Assert.Single(home.Extras.Get("gratin").Tried ?? []).Withdrawn);

        _ = await SendAsync(client, HttpMethod.Post, "/diary/sync", new AppDiarySyncRequest([pain], []), token);
        Assert.True(Assert.Single(home.Extras.Get("gratin").Tried ?? []).Withdrawn);

        AllGood();
        _ = await SendAsync(client, HttpMethod.Post, "/diary/sync", new AppDiarySyncRequest([pain], []), token);
        Assert.False(Assert.Single(home.Extras.Get("gratin").Tried ?? []).Withdrawn);
    }

    private static string SignedInDevice(SyncFactory factory, string? profileId)
    {
        var store = factory.Services.GetRequiredService<AccountStore>();
        Assert.True(store.TryCreate(new Account { Id = "a1", Name = "Alex", ProfileId = profileId, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        return store.CreateDeviceToken("a1", "iPhone")!.Value.Token;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string route, object? body, string? token)
    {
        using var request = new HttpRequestMessage(method, AppApi.Prefix + route);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        return await client.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>(Json))!;
        }
    }

    private sealed class SyncFactory(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .ConfigureServices(services =>
                {
                    _ = services.RemoveAll<IRecipeQuery>();
                    _ = services.AddSingleton(query);
                });
    }
}
