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

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-devicedata-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly DeviceFactory _factory;
    private readonly Network _network = new();
    private readonly AppApiClient _api;
    private readonly string _me;
    private DeviceData _device;

    public AppDeviceDataTests()
    {
        _ = Directory.CreateDirectory(_dir);
        AddRecipe("r1", "Suppe");
        AddRecipe("r2", "Salat");
        _factory = new DeviceFactory(_dir, _query);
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
        Directory.Delete(_dir, recursive: true);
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
    public async Task ARecipeInTheTrash_LeavesTheDevice_AndComesBackWhenRestored()
    {
        _ = await _device.SyncAsync();
        Home.Extras.SetDeleted("r1", DateTimeOffset.UtcNow);
        _ = await _device.SyncAsync();

        Assert.Equal(["r2"], _device.Recipes().Select(r => r.Recipe.Id));

        Home.Extras.SetDeleted("r1", null);
        _ = await _device.SyncAsync();
        Assert.NotNull(_device.Recipe("r1"));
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
        _device.LogMeal(_me, DateTimeOffset.UtcNow, null, Network.Unreadable);
        _device.LogNoComplaints(_me, DateTimeOffset.UtcNow);
        // Not a person of this household.
        _device.LogMeal("p-weg", DateTimeOffset.UtcNow, null, "Reis");

        Assert.Null(await _device.SendAsync());

        Assert.Equal("r2", Assert.Single(Home.MealPlan.GetAll()).RecipeId);
        Assert.Equal(2, Home.Diary.For(_me).Count);
        Assert.Equal(2, _device.Diary()!.Entries.Count);
        var refused = _device.Refused();
        Assert.Equal("r1", Assert.Single(refused.OfType<MealPlanned>()).RecipeId);
        Assert.Equal(["Reis", Network.Unreadable], refused.OfType<DiaryAdded>().Select(d => d.Entry.Text).Order(StringComparer.Ordinal));

        _device.ClearRefused();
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

    [Fact]
    public async Task SigningOutDeletesEverythingButOnlyOnceTheTokenIsEnded()
    {
        _ = await _device.SyncAsync();
        _network.Offline = true;
        _ = await Assert.ThrowsAsync<AppApiException>(() => _device.SignOutAsync());
        Assert.NotNull(_device.Household);

        _network.Offline = false;
        await _device.SignOutAsync();

        Assert.Null(_device.Household);
        Assert.Empty(_device.Recipes());
        Assert.Equal(AppApiFailure.SignedOut, await _device.SyncAsync());
    }

    private DeviceData Open() => new(Path.Combine(_dir, "device.db"), _api);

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

    /// <summary>The way to the server: can be gone, lose the answers or fail on one route.</summary>
    private sealed class Network : DelegatingHandler
    {
        public const string Unreadable = "unlesbar";

        public bool Offline { get; set; }

        public bool LoseAnswers { get; set; }

        public string? Broken { get; set; }

        public List<string> Requests { get; } = [];

        public List<string?> Tokens { get; } = [];

        public Action<string>? OnRequest { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            Tokens.Add(request.Headers.Authorization?.Parameter);
            OnRequest?.Invoke(path);
            if (Offline)
            {
                throw new HttpRequestException("offline");
            }

            if (Broken is { } broken && path.Contains(broken, StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }

            if (request.Content is { } content && await content.ReadAsStringAsync(cancellationToken) is var body
                && body.Contains(Unreadable, StringComparison.Ordinal))
            {
                request.Content = new StringContent(
                    body.Replace("\"Meal\"", "\"Snack\"", StringComparison.Ordinal), System.Text.Encoding.UTF8, "application/json");
            }

            var answer = await base.SendAsync(request, cancellationToken);
            if (LoseAnswers && request.Method == HttpMethod.Post)
            {
                answer.Dispose();
                throw new HttpRequestException("connection reset");
            }

            return answer;
        }
    }

    private sealed class DeviceFactory(string dir, IRecipeQuery query) : WebApplicationFactory<Program>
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
                    // As in production: only the development server throws on a body it cannot read.
                    _ = services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
                });
    }
}
