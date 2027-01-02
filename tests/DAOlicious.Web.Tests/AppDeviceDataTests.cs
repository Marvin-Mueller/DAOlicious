using System.IO.Compression;
using System.Net;
using System.Text.Json;
using DAOlicious.App.Core;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The device's cache and outbox (docs/plans/native-app.md, 18c-2b2) against the real server:
/// recipes and household data without a connection, and changes that arrive once, in order,
/// after lost answers, restarts and changes the server refuses.
/// </summary>
public sealed class AppDeviceDataTests : IAsyncDisposable
{
    private static readonly IntoleranceSettings Histamine = new(HistamineActive: true, LactoseActive: false, AssumeFresh: true);

    private readonly TestDataDir _dir = new("dao-devicedata-");
    private readonly FakeRecipeQuery _query = new();
    private readonly DeviceTestServer _factory;
    private readonly DeviceNetwork _network = new();
    private readonly AppApiClient _api;
    private readonly string _me;
    private DeviceData _device;

    public AppDeviceDataTests()
    {
        _ = Directory.CreateDirectory(_dir);
        AddRecipe("r1", "Suppe");
        AddRecipe("r2", "Salat");
        _factory = new DeviceTestServer(_dir, _query);
        _api = new AppApiClient(_factory.CreateDefaultClient(_network));
        _me = Home.People.Save(null, "Luca", Histamine).Id;
        _api.Token = SignIn("a1", _me);
        _device = Open();
    }

    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _device.Dispose();
        _network.Dispose();
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public async Task EverythingIsThereWithoutAConnectionAfterOneSync()
    {
        Assert.Null(_device.Household);
        Assert.Null(_device.ShoppingList());

        Assert.Null(await _device.SyncAsync());
        _network.Offline = true;
        Restart();

        Assert.Equal(AppApiFailure.Offline, await _device.SyncAsync());
        Assert.Equal(["Suppe", "Salat"], _device.Recipes().Select(r => r.Recipe.Title));
        Assert.Equal("2026-12-01", _device.Recipes()[0].AddedAt);
        Assert.Equal(Verdict.Red, _device.Household!.VerdictFor(_device.Recipe("r1")!, _me));
        Assert.Null(_device.Recipe("weg"));
        Assert.Empty(_device.ShoppingList()!.Lines);
        Assert.Empty(_device.WeekPlan()!.Meals);
        Assert.Contains(_device.Diary()!.People, p => p.Id == _me);
    }

    [Fact]
    public async Task RecipesAreReadAndSentAgainOnlyWhenSomethingChanged()
    {
        _ = await _device.SyncAsync();
        var reads = _query.GetByIdCallCount;

        _ = await _device.SyncAsync();
        Assert.Equal(reads, _query.GetByIdCallCount);

        // Another household change moves the stamp: the server looks again but sends no recipe.
        _ = Home.People.Save(null, "Kim", Histamine);
        var known = await _api.StoredRecipesAsync(null);
        Assert.Null((await _api.StoredRecipesAsync("alt." + known.Version.Split('.')[1])).Recipes);
        _ = await _device.SyncAsync();
        Assert.Equal(2, _device.Recipes().Count);

        AddRecipe("r3", "Kuchen");
        _ = Home.People.Save(null, "Robin", Histamine);
        _ = await _device.SyncAsync();
        Assert.Equal(3, _device.Recipes().Count);
    }

    [Fact]
    public async Task ARecipeBringsItsOriginalAndWhatTheHouseholdAdded()
    {
        var ours = _query.GetById("r1")!;
        _query.Setup("r1", ours with { Title = "Unsere Suppe", Own = new OwnVersionNote(1, 0) });
        _query.Originals["r1"] = ours;
        Home.Extras.SetFavorite("r1", true);
        Home.Extras.SetServings("r1", 6);
        Home.Extras.SetNote("r1", "Mehr Zitrone");

        _ = await _device.SyncAsync();

        var stored = _device.StoredRecipe("r1")!;
        Assert.Equal(("Unsere Suppe", "Suppe"), (stored.Recipe.Title, stored.Original?.Title));
        Assert.Equal(new AppRecipeExtras(Favorite: true, 6, "Mehr Zitrone"), stored.Extras);
        Assert.Equal((null, null), (_device.StoredRecipe("r2")!.Original, _device.StoredRecipe("r2")!.Extras));
    }

    [Fact]
    public async Task ARecipeNamesTheOwnRecipesItsLinesFollow_ExceptThoseInTheTrash()
    {
        var soup = _query.GetById("r1")!;
        _query.Setup("r1", soup with { Ingredients = [new RecipeIngredientDto("1 l Bouillon", "bouillon", 1, "l", "Supporting"), new RecipeIngredientDto("Pesto", "pesto", null, null, "Supporting")] });
        _query.Links.AddRange([new("Bouillon", "r2", "Unsere Bouillon"), new("pesto", "r9", "Unser Pesto"), new("essig", "r2", "Essig")]);
        Home.Extras.SetDeleted("r9", DateTimeOffset.UtcNow);

        _ = await _device.SyncAsync();

        Assert.Equal([new StoredHomemadeLink("Bouillon", "r2", "Unsere Bouillon")], _device.StoredRecipe("r1")!.Homemade!);
        Assert.Null(_device.StoredRecipe("r2")!.Homemade);
    }

    [Fact]
    public async Task TheRecipesTravelCompressedAndAreTheOnesTheRecipeRouteGives()
    {
        using var plain = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/app/v1/stored-recipes");
        request.Headers.Add("Authorization", "Bearer " + _api.Token);
        request.Headers.Add("Accept-Encoding", "gzip");

        using var answer = await plain.SendAsync(request);

        Assert.Equal("gzip", Assert.Single(answer.Content.Headers.ContentEncoding));
        await using var body = new GZipStream(await answer.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        var recipes = (await JsonSerializer.DeserializeAsync<AppStoredRecipesResponse>(body, AppApiContract.JsonOptions))!.Recipes!;
        Assert.Equal(
            JsonSerializer.Serialize(await _api.RecipeAsync("r1"), AppApiContract.JsonOptions),
            JsonSerializer.Serialize(recipes[0].Recipe, AppApiContract.JsonOptions));
    }

    /// <summary>What ingest stored, read from a recipe DB: every part of it has to survive the way to the device.</summary>
    [Fact]
    public async Task ARecipeFromTheDatabaseArrivesAsTheServerReadIt()
    {
        var db = Path.Combine(_dir, "stored.db");
        await using (var connection = new SqliteConnection($"Data Source={db}"))
        {
            await connection.OpenAsync();
            await using var create = connection.CreateCommand();
            create.CommandText = """
                CREATE TABLE recipes (
                    id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                    has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                    instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                    rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL, step_tags_json TEXT);
                INSERT INTO recipes VALUES
                    ('pasta', 'Pasta', 'manual', 1, 0,
                     '[{"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting","split":{"step":1,"at":"pot"}}]',
                     '[{"display_name":"Sahne","canonical_name":"sahne","role":"supporting","lactose":"High","contains":["Milk"],"doses":{"lactose":"High"},"alternatives":[{"to_display":"Haferrahm","ratio":1,"units":[{"from":["ml"],"per":100,"amount":1,"unit":"Becher"}],"remaining":{"histamine_class":"WellTolerated","lactose":"None"}}]}]',
                     '["Salat waschen.", "Sahne kochen."]', 5, 10, NULL, NULL, NULL, '2026-12-08', '[["kids"], []]'),
                    ('brot', 'Brot', 'manual', 0, 0, '[]', '[]', '["Backen."]', NULL, NULL, NULL, NULL, NULL, '2026-12-08', NULL);
                """;
            _ = await create.ExecuteNonQueryAsync();
        }

        var stored = new SqliteRecipeQuery($"Data Source={db}");
        foreach (var id in new[] { "pasta", "brot" })
        {
            _query.Setup(id, stored.GetById(id));
            _query.Items.Add(new RecipeListItem(id, id, "manual", Verdict.Green, false, []));
        }

        Assert.Null(await _device.SyncAsync());

        Assert.True(_device.Recipe("pasta")!.StepTags!.Has(0, StepTags.Kids));
        foreach (var id in new[] { "pasta", "brot" })
        {
            Assert.Equal(
                JsonSerializer.Serialize(stored.GetById(id), AppApiContract.JsonOptions),
                JsonSerializer.Serialize(_device.Recipe(id), AppApiContract.JsonOptions));
        }
    }

    [Fact]
    public async Task ARecipeInTheTrashIsNotOnTheDevice()
    {
        _ = await _device.SyncAsync();

        Home.Extras.SetDeleted("r1", DateTimeOffset.UtcNow);
        Assert.Null(await _device.SyncAsync());
        Assert.Equal(["Salat"], _device.Recipes().Select(r => r.Recipe.Title));

        Home.Extras.SetDeleted("r1", null);
        Assert.Null(await _device.SyncAsync());
        Assert.Equal(2, _device.Recipes().Count);
    }

    [Fact]
    public async Task ChangesMadeOfflineSurviveARestartAndArriveOnce()
    {
        _ = await _device.SyncAsync();
        _network.Offline = true;
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);

        _device.AddLine("Hafermilch");
        _device.Tick("HAFERMILCH", true);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        _device.LogMeal(_me, DateTimeOffset.UtcNow.AddHours(-1), _device.Recipe("r2"));
        Assert.Equal(AppApiFailure.Offline, await _device.SendAsync());
        Restart();

        Assert.True(Assert.Single(_device.ShoppingList()!.Lines).Done);
        Assert.Equal("Suppe", Assert.Single(_device.WeekPlan()!.Meals).RecipeTitle);
        var entry = Assert.Single(_device.Diary()!.Entries);
        Assert.Equal("Salat", entry.Title);
        Assert.Empty(Home.ShoppingList.GetAll());

        // The server stores everything, but no answer gets back: the device sends it again.
        _network.Offline = false;
        _network.LoseAnswers = true;
        Assert.Equal(AppApiFailure.Offline, await _device.SendAsync());
        _network.LoseAnswers = false;
        Assert.Null(await _device.SendAsync());

        Assert.True(Assert.Single(Home.ShoppingList.GetAll()).Done);
        Assert.Equal("r1", Assert.Single(Home.MealPlan.GetAll()).RecipeId);
        Assert.Equal(entry.Id, Assert.Single(Home.Diary.For(_me)).Id);
        Assert.Equal(Home.MealPlan.GetAll()[0].Id, Assert.Single(_device.WeekPlan()!.Meals).Id);

        _network.Requests.Clear();
        Assert.Null(await _device.SendAsync());
        Assert.Empty(_network.Requests);
    }

    [Fact]
    public async Task AMealCanBeRemovedBeforeTheDeviceKnowsItsServerId()
    {
        _ = await _device.SyncAsync();
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);

        // Never sent: both changes just disappear.
        _device.Plan(tomorrow, MealSlot.Lunch, _device.Recipe("r1")!, "alle");
        _device.SetLeftovers(Assert.Single(_device.WeekPlan()!.Meals).Id, true);
        _device.RemoveMeal(_device.WeekPlan()!.Meals[0].Id);
        _network.Requests.Clear();
        Assert.Null(await _device.SendAsync());
        Assert.Empty(_network.Requests);

        // Sent without an answer: the server has the meal, so it is removed there under its own id.
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        var local = _device.WeekPlan()!.Meals[0].Id;
        _network.LoseAnswers = true;
        _ = await _device.SendAsync();
        _ = Assert.Single(Home.MealPlan.GetAll());
        _device.RemoveMeal(local);
        Assert.Empty(_device.WeekPlan()!.Meals);
        _network.LoseAnswers = false;
        Assert.Null(await _device.SendAsync());
        Assert.Empty(Home.MealPlan.GetAll());
        Assert.Empty(_device.WeekPlan()!.Meals);

        // Answered meanwhile, while the screen still shows the device's id.
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r2")!, "alle");
        local = _device.WeekPlan()!.Meals[0].Id;
        _ = await _device.SendAsync();
        _device.RemoveMeal(local);
        Assert.Empty(_device.WeekPlan()!.Meals);
        Assert.Null(await _device.SendAsync());
        Assert.Empty(Home.MealPlan.GetAll());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADishPlannedTwiceOfflineIsRemovedOnce(bool firstPlanReachedTheServer)
    {
        _ = await _device.SyncAsync();
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        if (firstPlanReachedTheServer)
        {
            _network.LoseAnswers = true;
            _ = await _device.SendAsync();
            _network.LoseAnswers = false;
            _ = Assert.Single(Home.MealPlan.GetAll());
        }

        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, _me);
        _device.RemoveMeal(Assert.Single(_device.WeekPlan()!.Meals).Id);
        Assert.Empty(_device.WeekPlan()!.Meals);

        Assert.Null(await _device.SyncAsync());
        Assert.Empty(_device.WeekPlan()!.Meals);
        Assert.Empty(Home.MealPlan.GetAll());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADishPlannedAgainStaysRemovedWhenAnswersGetLost(bool removedByAnotherPhone)
    {
        _ = await _device.SyncAsync();
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        Assert.Null(await _device.SyncAsync());
        if (removedByAnotherPhone)
        {
            Home.MealPlan.Remove(Assert.Single(Home.MealPlan.GetAll()).Id, tomorrow.AddDays(-1));
        }

        _network.LoseAnswers = true;
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, _me);
        _ = await _device.SendAsync();
        _device.RemoveMeal(Assert.Single(_device.WeekPlan()!.Meals).Id);
        Assert.Empty(_device.WeekPlan()!.Meals);
        _ = await _device.SendAsync();
        _network.LoseAnswers = false;

        Assert.Null(await _device.SyncAsync());
        Assert.Empty(_device.WeekPlan()!.Meals);
        Assert.Empty(Home.MealPlan.GetAll());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADishPlannedAndMovedOfflineArrivesOnceOnItsNewDay(bool answersGetLost)
    {
        _ = await _device.SyncAsync();
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        var shown = Assert.Single(_device.WeekPlan()!.Meals).Id;
        _device.MoveMeal(shown, tomorrow.AddDays(1), MealSlot.Lunch);
        Assert.Equal((tomorrow.AddDays(1), MealSlot.Lunch), Where(_device.WeekPlan()!.Meals));
        if (answersGetLost)
        {
            _network.LoseAnswers = true;
            _ = await _device.SendAsync();
            _ = await _device.SendAsync();
            _network.LoseAnswers = false;
        }

        Assert.Null(await _device.SyncAsync());

        Assert.Equal((tomorrow.AddDays(1), MealSlot.Lunch), Where(Home.MealPlan.GetAll()));
        Assert.Equal((tomorrow.AddDays(1), MealSlot.Lunch), Where(_device.WeekPlan()!.Meals));
        Assert.Empty(_device.Refused());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AMovedDishCanBeRemovedBeforeTheMoveWasSent(bool answersGetLost)
    {
        _ = await _device.SyncAsync();
        var tomorrow = _device.WeekPlan()!.Today.AddDays(1);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        _device.MoveMeal(Assert.Single(_device.WeekPlan()!.Meals).Id, tomorrow.AddDays(1), MealSlot.Dinner);
        if (answersGetLost)
        {
            _network.LoseAnswers = true;
            _ = await _device.SendAsync();
            _network.LoseAnswers = false;
        }

        _device.RemoveMeal(Assert.Single(_device.WeekPlan()!.Meals).Id);
        Assert.Empty(_device.WeekPlan()!.Meals);

        Assert.Null(await _device.SyncAsync());
        Assert.Empty(_device.WeekPlan()!.Meals);
        Assert.Empty(Home.MealPlan.GetAll());
    }

    [Fact]
    public async Task ADishMovedTwiceAndPlannedAgainBetweenStaysTwoDishesWhenAnswersGetLost()
    {
        _ = await _device.SyncAsync();
        var first = _device.WeekPlan()!.Today;
        _device.Plan(first, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        Assert.Null(await _device.SendAsync());
        var id = Assert.Single(_device.WeekPlan()!.Meals).Id;

        _device.MoveMeal(id, first.AddDays(1), MealSlot.Dinner);
        _device.MoveMeal(id, first.AddDays(2), MealSlot.Dinner);
        _device.Plan(first.AddDays(1), MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        for (var i = 0; i < 3; i++)
        {
            _network.LoseAnswers = true;
            _ = await _device.SendAsync();
            _network.LoseAnswers = false;
            _ = await _device.SendAsync();
        }

        Assert.Equal([first.AddDays(1), first.AddDays(2)], Home.MealPlan.GetAll().Select(m => m.Day).Order());
        Assert.Equal([first.AddDays(1), first.AddDays(2)], _device.WeekPlan()!.Meals.Select(m => m.Day));
    }

    [Theory]
    [InlineData("r1")]
    [InlineData("r2")]
    public async Task ADishPlannedAgainStaysRemovedWhileAMoveWaits(string moved)
    {
        _ = await _device.SyncAsync();
        var today = _device.WeekPlan()!.Today;
        var tomorrow = today.AddDays(1);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        _device.Plan(tomorrow, MealSlot.Lunch, _device.Recipe("r2")!, "alle");
        Assert.Null(await _device.SyncAsync());
        string IdOf(string recipe)
        {
            return _device.WeekPlan()!.Meals.Single(m => m.RecipeId == recipe).Id;
        }

        Home.MealPlan.Remove(IdOf("r1"), today);
        _device.Plan(tomorrow, MealSlot.Dinner, _device.Recipe("r1")!, _me);
        _device.MoveMeal(IdOf(moved), tomorrow.AddDays(1), MealSlot.Dinner);
        _device.RemoveMeal(IdOf("r1"));

        Assert.Null(await _device.SyncAsync());
        Assert.Equal("r2", Assert.Single(Home.MealPlan.GetAll()).RecipeId);
        Assert.Equal("r2", Assert.Single(_device.WeekPlan()!.Meals).RecipeId);
    }

    [Fact]
    public async Task ADishIsFoundUnderTheIdItHadBeforeTheServerGaveItOne()
    {
        _ = await _device.SyncAsync();
        _device.Plan(_device.WeekPlan()!.Today, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        var local = Assert.Single(_device.WeekPlan()!.Meals).Id;
        Assert.Null(await _device.SendAsync());

        Assert.NotEqual(local, _device.PlannedMeal(local)!.Id);
        Assert.Null(_device.PlannedMeal("weg"));
    }

    [Fact]
    public async Task AMoveTheServerRefusesNamesTheDish_WhichStaysWhereItWas()
    {
        _ = await _device.SyncAsync();
        var today = _device.WeekPlan()!.Today;
        _device.Plan(today, MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        Assert.Null(await _device.SendAsync());
        Assert.Null(_device.RefusedMeals());

        _device.MoveMeal(Assert.Single(_device.WeekPlan()!.Meals).Id, today.AddDays(PlanDays.Ahead + 1), MealSlot.Dinner);
        Assert.Null(await _device.SendAsync());

        Assert.Equal(["Suppe"], _device.RefusedMeals());
        Assert.Equal((today, MealSlot.Dinner), Where(_device.WeekPlan()!.Meals));
    }

    [Fact]
    public async Task ThePlanBringsAVisitorToTodaysTable_UntilATap()
    {
        var mia = Home.People.Save(null, "Mia", Histamine);
        Home.People.SetVisitor(mia.Id, visitor: true);
        _ = await _device.SyncAsync();
        Assert.DoesNotContain(mia.Id, _device.Today()!.Party.People.Select(p => p.Id));

        // The kitchen's day: until four in the morning it is still yesterday's.
        var day = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime.AddHours(-PartySelection.ResetHour));
        Assert.True(Home.MealPlan.Add(day, MealSlot.Dinner, "r1", "Suppe", $"{_me},{mia.Id}", day));
        _ = await _device.SyncAsync();

        Assert.Equal(mia.Id, Assert.Single(_device.Today()!.Joined).Person.Id);
        Assert.DoesNotContain(mia, _device.PartyFor(day.AddDays(2))!.People);
        _device.Choose("guests", "plus");
        Assert.Equal(mia.Id, Assert.Single(_device.Today()!.Joined).Person.Id);
        _device.Choose("person", mia.Id);
        Assert.DoesNotContain(mia.Id, _device.Today()!.Party.People.Select(p => p.Id));
        Assert.Empty(_device.Today()!.Joined);
        Assert.Equal(_device.Today()!.Party.Key, _device.PartyFor(day.AddDays(2))!.Key);
    }

    [Fact]
    public async Task ACookedDishIsLoggedOncePerPerson_AndOnlyToday()
    {
        _ = Home.People.Save(null, "Kim", Histamine);
        _ = await _device.SyncAsync();
        var today = DateOnly.FromDateTime(TimeProvider.System.GetLocalNow().DateTime);
        var meal = new PlannedMeal("m1", today, MealSlot.Dinner, "r1", "Suppe", "alle");
        Assert.Null(_device.IsCooked(meal with { Day = today.AddDays(1) }));
        Assert.Null(_device.IsCooked(meal with { Day = today.AddDays(-1) }));

        _device.LogMeal(_me, DateTimeOffset.UtcNow, _device.Recipe("r1"));
        Assert.False(_device.IsCooked(meal));
        _device.LogCooked(meal);
        Assert.True(_device.IsCooked(meal));
        _device.LogCooked(meal);
        var deleted = meal with { RecipeId = "weg", RecipeTitle = "Auflauf" };
        _device.LogCooked(deleted);
        Assert.True(_device.IsCooked(deleted));
        _device.LogCooked(deleted);
        Assert.Null(await _device.SyncAsync());
        Assert.True(_device.IsCooked(deleted));

        var people = _device.Household!.People.Count;
        Assert.True(people > 1);
        Assert.Equal(people, _device.Diary()!.Entries.Count(e => e.RecipeId == "r1"));
        Assert.Equal(people, _device.Diary()!.Entries.Count(e => e.Title == "Auflauf"));
    }

    [Fact]
    public async Task ALongOwnLineKeepsTheTickMadeBeforeTheFirstAnswer()
    {
        _ = await _device.SyncAsync();
        _device.AddLine("  " + new string('x', 300));
        _device.Tick(Assert.Single(_device.ShoppingList()!.Lines).Key, true);

        Assert.Null(await _device.SendAsync());

        Assert.True(Assert.Single(Home.ShoppingList.GetAll()).Done);
        Assert.True(Assert.Single(_device.ShoppingList()!.Lines).Done);
    }

    [Fact]
    public async Task AChangeTheServerRefusesIsNamedAndTheOthersArrive()
    {
        _ = await _device.SyncAsync();
        var today = _device.WeekPlan()!.Today;
        _device.Plan(today.AddDays(-3), MealSlot.Dinner, _device.Recipe("r1")!, "alle");
        _device.Plan(today, MealSlot.Dinner, _device.Recipe("r2")!, "alle");
        // A kind of entry this server cannot read yet: it answers 400 for the whole request.
        _device.LogMeal(_me, DateTimeOffset.UtcNow, null, "Brot");
        _device.LogMeal(_me, DateTimeOffset.UtcNow, null, DeviceNetwork.Unreadable);
        _device.LogNoComplaints(_me, DateTimeOffset.UtcNow);
        // Not a person of this household.
        _device.LogMeal("p-weg", DateTimeOffset.UtcNow, null, "Reis");

        Assert.Null(await _device.SendAsync());

        Assert.Equal("r2", Assert.Single(Home.MealPlan.GetAll()).RecipeId);
        Assert.Equal(2, Home.Diary.For(_me).Count);
        Assert.Equal(2, _device.Diary()!.Entries.Count);
        var refused = _device.Refused();
        Assert.Equal("r1", Assert.Single(refused.OfType<MealPlanned>()).RecipeId);
        Assert.Equal(["Reis", DeviceNetwork.Unreadable], refused.OfType<DiaryAdded>().Select(d => d.Entry.Text).Order(StringComparer.Ordinal));

        _device.ClearRefused(OutboxLane.Diary);
        Assert.Equal("r1", Assert.IsType<MealPlanned>(Assert.Single(_device.Refused())).RecipeId);
        _device.ClearRefused(OutboxLane.Plan);
        Assert.Empty(_device.Refused());
        _network.Requests.Clear();
        _ = await _device.SendAsync();
        Assert.Empty(_network.Requests);
    }

    [Fact]
    public async Task AFailingPartDoesNotHoldBackTheOthers()
    {
        _ = await _device.SyncAsync();
        _device.AddLine("Brot");
        _device.LogNoComplaints(_me, DateTimeOffset.UtcNow);
        _network.Broken = "/shopping-list";

        Assert.Equal(AppApiFailure.ServerError, await _device.SendAsync());
        _ = Assert.Single(Home.Diary.For(_me));
        _ = Assert.Single(_device.ShoppingList()!.Lines);

        _network.Broken = null;
        Assert.Null(await _device.SendAsync());
        Assert.Equal("Brot", Assert.Single(Home.ShoppingList.GetAll()).Name);
    }

    [Fact]
    public async Task AnotherAccountNeverSeesOrSendsTheChangesOfTheFirst()
    {
        _ = await _device.SyncAsync();
        _device.AddLine("Geheim");

        _api.Token = SignIn("a2", personId: null);
        Assert.Null(await _device.SendAsync());

        Assert.Empty(Home.ShoppingList.GetAll());
        Assert.Null(_device.ShoppingList());
        Assert.Null(await _device.SyncAsync());
        Assert.Empty(_device.ShoppingList()!.Lines);
    }

    [Fact]
    public async Task ASignInDuringARunDoesNotSendTheRestForTheNewAccount()
    {
        _ = await _device.SyncAsync();
        var (first, second) = (_api.Token, SignIn("a2", personId: null));
        _device.AddLine("Brot");
        _device.LogNoComplaints(_me, DateTimeOffset.UtcNow);
        _network.Tokens.Clear();
        _network.OnRequest = path => _api.Token = path.Contains("/shopping-list", StringComparison.Ordinal) ? second : _api.Token;

        Assert.Null(await _device.SendAsync());

        Assert.Equal(second, _api.Token);
        Assert.Equal([first, first], _network.Tokens);
    }

    [Fact]
    public async Task AChangeMadeAfterASignInDuringARunIsNotSentForTheFirstAccount()
    {
        _ = await _device.SyncAsync();
        var second = SignIn("a2", personId: null);
        _device.AddLine("Brot");
        _network.OnRequest = _ =>
        {
            _network.OnRequest = null;
            _api.Token = second;
            _device.AddLine("Milch");
            _device.LogNoComplaints(_me, DateTimeOffset.UtcNow);
        };

        Assert.Null(await _device.SendAsync());

        Assert.Equal("Brot", Assert.Single(Home.ShoppingList.GetAll()).Name);
        Assert.Empty(Home.Diary.For(_me));
    }

    private DeviceData Open() => new(Path.Combine(_dir, "device.db"), _api);

    [Fact]
    public async Task WhatIsKeptWithARecipeCountsOfflineAndArrivesOnce()
    {
        _ = await _device.SyncAsync();
        _network.Offline = true;

        _device.SetFavorite("r1", true);
        _device.SetServings("r1", 6);
        _device.SetNote("r1", "  Mehr Zitrone\r\nund Dill ");
        var expected = new AppRecipeExtras(Favorite: true, 6, "Mehr Zitrone\nund Dill");
        Assert.Equal(expected, _device.StoredRecipe("r1")!.Extras);
        Assert.Equal(AppApiFailure.Offline, await _device.SendAsync());
        Restart();
        // The shopping list says "not synced yet" only for its own changes.
        Assert.Equal((true, false), (_device.IsWaiting(OutboxLane.Recipes), _device.IsWaiting(OutboxLane.Shopping)));
        Assert.Equal([expected, null], _device.Recipes().Select(r => r.Extras));

        _network.Offline = false;
        Assert.Null(await _device.SendAsync());

        Assert.False(_device.HasWaiting);
        Assert.Equal([expected, null], _device.Recipes().Select(r => r.Extras));
        var stored = Home.Extras.Get("r1");
        Assert.Equal((true, 6, "Mehr Zitrone\nund Dill"), (stored.Favorite, stored.Servings, stored.Note));
        _ = Assert.NotNull(stored.FavoriteSince);

        _device.SetNote("r1", null);
        _device.SetFavorite("r1", false);
        Assert.Null(await _device.SendAsync());
        Assert.Equal(new AppRecipeExtras(Favorite: false, 6, null), _device.StoredRecipe("r1")!.Extras);
        Assert.Null(Home.Extras.Get("r1").Note);
    }

    /// <summary>The stored recipes are then no longer what the server's version names, so "nothing changed" would keep the old state.</summary>
    [Fact]
    public async Task AChangeTakenBackOnTheWebArrivesOnTheDevice()
    {
        _ = await _device.SyncAsync();
        _device.SetFavorite("r1", true);
        Assert.Null(await _device.SendAsync());
        Assert.True(_device.StoredRecipe("r1")!.Extras!.Favorite);

        Home.Extras.SetFavorite("r1", false);
        Assert.Null(await _device.SyncAsync());

        Assert.Null(_device.StoredRecipe("r1")!.Extras);
        Assert.Null(_device.Recipes()[0].Extras);
    }

    [Fact]
    public async Task TheRecipesOwnPortionsStoreNothing()
    {
        _query.Setup("r1", _query.GetById("r1")! with { Servings = 4 });
        _ = await _device.SyncAsync();
        _device.SetServings("r1", 6);
        Assert.Null(await _device.SendAsync());
        Assert.Equal(6, Home.Extras.Get("r1").Servings);

        _device.SetServings("r1", 4);
        Assert.Null(_device.StoredRecipe("r1")!.Extras);
        Assert.Null(await _device.SendAsync());

        Assert.Null(_device.StoredRecipe("r1")!.Extras);
        Assert.Null(Home.Extras.Get("r1").Servings);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => _device.SetServings("r1", Portions.MaxServings + 1));
    }

    [Fact]
    public async Task AChangeToARecipeThatIsGoneIsNamedAndTheOthersArrive()
    {
        _ = await _device.SyncAsync();
        _device.SetFavorite("weg", true);
        _device.SetNote("r2", "Mit Dill");

        Assert.Null(await _device.SendAsync());

        Assert.Equal([new FavoriteSet("weg", true)], _device.Refused());
        Assert.Equal("Mit Dill", Home.Extras.Get("r2").Note);
        Assert.False(Home.Extras.Get("weg").Favorite);
    }

    [Fact]
    public async Task ANoteOnARecipeInTheTrashIsRefused()
    {
        _ = await _device.SyncAsync();
        Home.Extras.SetDeleted("r1", DateTimeOffset.UtcNow);
        _device.SetNote("r1", "Mehr Salz");

        Assert.Null(await _device.SendAsync());

        Assert.Equal([new NoteWritten("r1", "Mehr Salz")], _device.Refused());
        Assert.Null(Home.Extras.Get("r1").Note);
    }

    [Fact]
    public async Task TheServerRefusesTooManyOrImpossibleChangesToRecipes()
    {
        var refused = await Assert.ThrowsAsync<AppApiException>(() => _api.SyncRecipesAsync(
            new([.. Enumerable.Repeat(new AppRecipeChange(AppRecipeChangeKind.Favorite, "r1"), 201)])));
        Assert.Equal(AppApiFailure.Rejected, refused.Failure);

        var answer = await _api.SyncRecipesAsync(new(
        [
            new(AppRecipeChangeKind.Servings, "r1", Servings: 0),
            new(AppRecipeChangeKind.Servings, "r1", Servings: 51),
            new(AppRecipeChangeKind.Favorite, null, Favorite: true),
            new(AppRecipeChangeKind.Favorite, "r1", Favorite: true),
        ]));

        Assert.Equal([0, 1, 2], answer.Rejected);
        Assert.Equal([new AppRecipeKept("r1", new AppRecipeExtras(Favorite: true, null, null))], answer.Recipes);
    }

    private static (DateOnly Day, MealSlot Meal) Where(IEnumerable<PlannedMeal> meals)
    {
        var meal = Assert.Single(meals);
        return (meal.Day, meal.Meal);
    }

    private void Restart()
    {
        _device.Dispose();
        _device = Open();
    }

    private void AddRecipe(string id, string title)
    {
        var tomato = new FlaggedIngredientDto("Tomate", "defining", "Avoid", [], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null);
        _query.Setup(id, new RecipeDetail(id, title, TestData.ValidUrl, Verdict.Red, HasUnfixableCore: true, [], [tomato], []));
        _query.Items.Add(new RecipeListItem(id, title, TestData.ValidUrl, Verdict.Red, true, ["Tomate"], AddedAt: "2026-12-01"));
    }

    private string SignIn(string id, string? personId)
    {
        var accounts = _factory.Services.GetRequiredService<AccountStore>();
        Assert.True(accounts.TryCreate(new Account { Id = id, Name = id, ProfileId = personId, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        return accounts.CreateDeviceToken(id, "iPhone")!.Value.Token;
    }
}
