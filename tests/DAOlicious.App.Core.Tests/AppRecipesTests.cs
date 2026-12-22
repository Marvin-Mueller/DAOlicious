using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core.Tests;

/// <summary>What the app's recipe screens read: samples before a sign-in, then the household's recipes rated for its party.</summary>
public sealed class AppRecipesTests : IDisposable
{
    private static readonly IntoleranceSettings Lactose = new(HistamineActive: false, LactoseActive: true, AssumeFresh: true);
    private static readonly PersonProfile Alex = new("p-alex", "Alex", IntoleranceSettings.Default with { HistamineActive = false, LactoseActive = false });
    private static readonly PersonProfile Robin = new("p-robin", "Robin", Lactose);
    private static readonly AppAccountInfo Account = new("a1", "Alex", "p-alex");

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-apprecipes-").FullName;
    private readonly Server _server = new();
    private readonly Safe _safe = new();
    private readonly HttpClient _http;
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly HouseholdSync _household;
    private readonly AppRecipes _recipes;

    public AppRecipesTests()
    {
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://dao.test/") };
        var client = new AppApiClient(_http);
        _session = new AppSession(client, new NoDialog(), _safe, "iPhone");
        _data = new DeviceData(Path.Combine(_dir, "household.db"), client);
        _household = new HouseholdSync(_session, _data);
        _recipes = new AppRecipes(_household, _session, new SampleRecipes([new(Recipe("s1", "Beispiel"), null)], Robin));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _household.Dispose();
        _data.Dispose();
        _session.Dispose();
        _http.Dispose();
        _server.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task SignedOutTheSamplesShow_AndNothingIsAsked()
    {
        await _session.RestoreAsync();
        await _household.RefreshAsync();

        Assert.Equal(["Beispiel"], _recipes.All().Select(r => r.Title));
        Assert.Equal(Verdict.Yellow, _recipes.Find("s1")!.Recipe.Verdict);
        Assert.Empty(_server.Paths);
    }

    [Fact]
    public async Task SignedInTheHouseholdsRecipesShow_RatedAndScaledForItsParty()
    {
        await SignInAsync();

        Assert.Null(_household.Problem);
        Assert.Equal([("r1", Verdict.Yellow)], _recipes.All().Select(r => (r.Id, r.Verdict)));
        Assert.Null(_recipes.Find("s1"));
        var shown = _recipes.Find("r1")!;
        Assert.Equal(["Alex", "Robin"], shown.Party.People.Select(p => p.Name));
        Assert.Equal([Verdict.Green, Verdict.Yellow], shown.Each.Select(e => e.Recipe.Verdict));
        // Two people, and the household says the recipe is for eight.
        Assert.Equal(0.25, shown.Factor, 3);
        Assert.Equal("Mehr Zitrone", shown.Extras?.Note);
    }

    [Fact]
    public async Task TheOriginalIsThereNextToOurVersion()
    {
        await SignInAsync();

        Assert.Equal("Unsere Suppe", _recipes.Find("r1")!.Recipe.Title);
        var original = _recipes.Find("r1", original: true)!;
        Assert.Equal("Suppe", original.Recipe.Title);
        Assert.NotNull(original.Own);
    }

    [Fact]
    public async Task BothVersionsShowTheOwnPhoto_WithoutTheColourOfTheSourcePicture()
    {
        var source = Recipe("r1", "Suppe") with { ImagePath = "/recipe-images/r1.jpg", ImageTone = "#aa5500" };
        _server.Recipes = [new(source with { Own = new OwnVersionNote(1, 0) }, "2026-12-01", source, Photo: "/recipes/photo/0a.jpg")];
        await SignInAsync();

        Assert.Equal(("/recipes/photo/0a.jpg", null), (_recipes.Find("r1")!.Recipe.ImagePath, _recipes.Find("r1")!.Recipe.ImageTone));
        Assert.Equal("/recipes/photo/0a.jpg", _recipes.Find("r1", original: true)!.Recipe.ImagePath);

        _server.Recipes = [new(source, "2026-12-01")];
        await _household.RefreshAsync();
        Assert.Equal((source.ImagePath, source.ImageTone), (_recipes.Find("r1")!.Recipe.ImagePath, _recipes.Find("r1")!.Recipe.ImageTone));
    }

    [Fact]
    public async Task WithoutAConnection_PagesReadAgainAndLeaveOutPicturesTheDeviceLacks()
    {
        _server.Recipes = [new(Recipe("r1", "Suppe") with { ImagePath = "/recipe-images/r1.jpg" }, "2026-12-01")];
        await SignInAsync();
        Assert.Equal("/recipe-images/r1.jpg", _recipes.All()[0].ImagePath);
        List<string?> seen = [];
        _household.Changed += (_, _) => seen.Add(_recipes.All()[0].ImagePath);

        _server.Offline = true;
        Assert.Null(await _data.Photos.OpenAsync("/recipe-images/r1.jpg"));
        Assert.Equal([null], seen);

        _server.Offline = false;
        await _household.RefreshAsync();
        Assert.Equal("/recipe-images/r1.jpg", seen[^1]);
    }

    [Fact]
    public async Task BothVersionsShareTheNumberTheSheetSets()
    {
        // The original names none, our version four: the page must not offer to set what the sheet already knows.
        _server.Recipes = [new(Recipe("r1", "Unsere Suppe") with { Own = new OwnVersionNote(1, 0) }, "2026-12-01", Recipe("r1", "Suppe") with { Servings = null })];
        await SignInAsync();

        Assert.Equal((4, 0.5), (_recipes.Find("r1")!.Servings, _recipes.Find("r1")!.Factor));
        Assert.False(_recipes.Find("r1")!.Unscaled);
        // An original without a number stays as written, and the page says so.
        Assert.True(_recipes.Find("r1", original: true)!.Unscaled);
        Assert.Equal((4, 1), (_recipes.Find("r1", original: true)!.Servings, _recipes.Find("r1", original: true)!.Factor));
    }

    [Fact]
    public async Task EachVersionsAmountsCountInItsOwnPortions()
    {
        _server.Recipes = [new(Recipe("r1", "Unsere Suppe") with { Own = new OwnVersionNote(1, 0) }, "2026-12-01", Recipe("r1", "Suppe") with { Servings = 8 })];
        await SignInAsync();

        Assert.Equal(0.5, _recipes.Find("r1")!.Factor);
        Assert.Equal(0.25, _recipes.Find("r1", original: true)!.Factor);
    }

    [Fact]
    public async Task ANoteTheServerRefused_IsKeptUntilSeen()
    {
        await SignInAsync();
        Assert.Null(_recipes.RefusedNotes());

        await _household.ChangeAsync(data => data.SetFavorite("weg", true));
        Assert.Empty(_recipes.RefusedNotes()!);

        await _household.ChangeAsync(data => data.SetNote("weg", "Mehr Salz"));
        Assert.Equal(["Mehr Salz"], _recipes.RefusedNotes());

        _household.ClearRefused(OutboxLane.Recipes);
        Assert.Null(_recipes.RefusedNotes());
    }

    [Fact]
    public async Task RedRecipesAreListedAsRed_AndOpen()
    {
        _server.Recipes = [new(Recipe("r2", "Shakshuka", core: true), null)];
        await SignInAsync();

        Assert.Equal(Verdict.Red, Assert.Single(_recipes.All()).Verdict);
        Assert.Equal(Verdict.Red, _recipes.Find("r2")!.Recipe.Verdict);
    }

    [Fact]
    public async Task WithoutAConnectionTheListWaitsAndSaysWhy_ThenArrives()
    {
        _server.Offline = true;
        await SignInAsync();
        Assert.Equal((AppRecipesState.Failed, AppApiFailure.Offline), (_recipes.State, _household.Problem));
        Assert.Empty(_recipes.All());

        _server.Offline = false;
        await _household.RefreshAsync();
        Assert.Equal(AppRecipesState.Ready, _recipes.State);

        _server.Offline = true;
        await _household.RefreshAsync();
        Assert.Equal(AppRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task SigningOutDeletesTheHouseholdFromTheDevice()
    {
        await SignInAsync();

        Assert.Null(await _session.SignOutAsync());
        await SettledAsync();

        Assert.Null(_data.Household);
        Assert.Empty(_data.Recipes());
        Assert.Equal(["Beispiel"], _recipes.All().Select(r => r.Title));
    }

    [Fact]
    public async Task ATokenTheServerEndedSignsOutAndDeletesToo()
    {
        await SignInAsync();
        _server.Refuses = true;

        await _household.RefreshAsync();
        await SettledAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_data.Household);
    }

    [Fact]
    public async Task ATokenTheServerEnded_DeletesTooWhenTheSafeCannotBeRead()
    {
        await SignInAsync();
        _server.Refuses = true;
        _safe.Unreadable = true;

        await _household.RefreshAsync();
        await SettledAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.False(_session.KeptUnread);
        Assert.Null(_safe.Content);
        Assert.Null(_data.Household);
    }

    [Fact]
    public async Task AStartWithoutAKeptSignIn_DeletesWhatAnEarlierOneLeft()
    {
        await LeaveAHouseholdBehindAsync();

        await _session.RestoreAsync();
        await SettledAsync();

        Assert.Null(_data.Household);
        Assert.Null(_data.AccountId);
    }

    [Fact]
    public async Task ASafeThatCannotBeRead_HidesTheHouseholdButKeepsIt()
    {
        await LeaveAHouseholdBehindAsync();
        _safe.Unreadable = true;

        await _session.RestoreAsync();
        await SettledAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Equal(["Beispiel"], _recipes.All().Select(r => r.Title));
        Assert.NotNull(_data.Household);

        _safe.Unreadable = false;
        _server.Offline = true;
        await SignInAsync();
        Assert.Equal(["r1"], _recipes.All().Select(r => r.Id));
    }

    [Theory]
    [InlineData("UPDATE state SET json = '{' WHERE name = 'household'")]
    [InlineData("UPDATE recipe SET json = '{'")]
    public async Task StoredDataThisBuildCannotRead_CountsAsNotArrived(string damage)
    {
        await SignInAsync();
        await using (var db = new SqliteConnection("Data Source=" + Path.Combine(_dir, "household.db")))
        {
            await db.OpenAsync();
            await using var command = db.CreateCommand();
#pragma warning disable CA2100 // Literals from the attributes above.
            command.CommandText = damage;
#pragma warning restore CA2100
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        _server.Offline = true;
        await _household.RefreshAsync();
        Assert.Empty(_recipes.All());
        Assert.Equal((AppRecipesState.Failed, AppApiFailure.Offline), (_recipes.State, _household.Problem));

        _server.Offline = false;
        await _household.RefreshAsync();
        Assert.Equal(["r1"], _recipes.All().Select(r => r.Id));
        Assert.Equal(AppRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task AnotherAccountNeverSeesWhatTheDeviceStillHolds()
    {
        await LeaveAHouseholdBehindAsync();
        _server.Offline = true;

        await SignInAsync(new AppAccountInfo("a2", "Kim", "p-kim"));

        Assert.NotNull(_data.Household);
        Assert.Empty(_recipes.All());
        Assert.Null(_recipes.Find("r1"));
        Assert.Equal(AppRecipesState.Failed, _recipes.State);
    }

    [Fact]
    public async Task UntilTheSignInIsRead_NothingShows()
    {
        Assert.Equal(AppRecipesState.Loading, _recipes.State);
        Assert.Empty(_recipes.All());
        Assert.Null(_recipes.Find("s1"));

        await _session.RestoreAsync();
        Assert.Equal(AppRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task WhenOnlyTheRecipesFail_TheListDoesNotClaimThereAreNone()
    {
        _server.Broken = "/stored-recipes";
        await SignInAsync();

        Assert.NotNull(_data.Household);
        Assert.Empty(_recipes.All());
        Assert.Equal((AppRecipesState.Failed, AppApiFailure.ServerError), (_recipes.State, _household.Problem));

        List<AppRecipesState> seen = [];
        _household.Changed += (_, _) => seen.Add(_recipes.State);
        _server.Broken = null;
        await _household.RefreshAsync();
        Assert.Equal([AppRecipesState.Loading, AppRecipesState.Ready], seen.Distinct());
        Assert.Equal(AppRecipesState.Ready, seen[^1]);
    }

    [Fact]
    public async Task NoRecipesAndNoneThatFits_AreTwoThings()
    {
        _server.Recipes = [];
        await SignInAsync();
        Assert.Empty(_recipes.All());
        Assert.Equal(AppRecipesState.Empty, _recipes.State);

        _server.Recipes = [new(Recipe("r2", "Shakshuka", core: true), null)];
        await _household.RefreshAsync();
        Assert.DoesNotContain(_recipes.All(), r => r.Verdict != Verdict.Red);
        Assert.Equal(AppRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task AChangeThatArrives_DoesNotHideThatTheRecipesNeverDid()
    {
        _server.Broken = "/stored-recipes";
        await SignInAsync();

        await _household.ChangeAsync(_ => { });

        Assert.Null(_household.Problem);
        Assert.Equal(AppRecipesState.Failed, _recipes.State);
    }

    [Fact]
    public async Task GuestsCountForTheAmountsOnly()
    {
        await SignInAsync();
        _ = _household.Choose("guests", "plus");
        _ = _household.Choose("guests", "plus");

        var shown = _recipes.Find("r1")!;
        Assert.Equal((2, 0.5), (shown.Guests, shown.Factor));
        Assert.Equal(2, shown.Each.Count);
    }

    /// <summary>The device's file as after a sign-out the app was closed in.</summary>
    private async Task LeaveAHouseholdBehindAsync()
    {
        using var http = new HttpClient(_server, disposeHandler: false) { BaseAddress = new Uri("https://dao.test/") };
        using var earlier = new DeviceData(Path.Combine(_dir, "household.db"), new AppApiClient(http) { Token = "t" });
        Assert.Null(await earlier.SyncAsync());
    }

    private async Task SignInAsync(AppAccountInfo? account = null)
    {
        _safe.Content = JsonSerializer.Serialize(new { Token = "t", Account = account ?? Account }, AppApiContract.JsonOptions);
        await _session.RestoreAsync();
        await SettledAsync();
    }

    /// <summary>Waits for what the household does in the background after the sign-in changed.</summary>
    private async Task SettledAsync()
    {
        for (var i = 0; i < 500 && !Settled; i++)
        {
            await Task.Delay(10);
        }

        Assert.True(Settled);
    }

    private bool Settled => !_household.Syncing
        && (_session.State != AppSessionState.SignedOut || _session.KeptUnread || _data.AccountId is null);

    private static RecipeDetail Recipe(string id, string title, bool core = false)
    {
        var free = new LoadDto("WellTolerated", false, "None", [], []);
        var cream = new FlaggedIngredientDto("Rahm", core ? "Defining" : "Supporting", "WellTolerated", [], FreshnessDependent: false, "High",
            core ? null : new SubstitutionDto("laktosefreier Rahm", "Any", "Equivalent", "", free), CanonicalName: "rahm");
        return new(id, title, "", Verdict.Green, core, [new RecipeIngredientDto("200 g Rahm", "rahm", 200, "g", cream.Role)], [cream], ["Rühren."], Servings: 4);
    }

    private sealed class Server : HttpMessageHandler
    {
        public bool Offline { get; set; }

        public bool Refuses { get; set; }

        /// <summary>The route that answers with a server error.</summary>
        public string? Broken { get; set; }

        public List<string> Paths { get; } = [];

        public IReadOnlyList<AppStoredRecipe> Recipes { get; set; } =
        [
            new(Recipe("r1", "Unsere Suppe") with { Own = new OwnVersionNote(1, 0) }, "2026-12-01", Recipe("r1", "Suppe"),
                new AppRecipeExtras(Favorite: true, 8, "Mehr Zitrone")),
        ];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath[AppApiContract.Prefix.Length..];
            Paths.Add(path);
            if (Offline)
            {
                throw new HttpRequestException("offline");
            }

            object? answer = path switch
            {
                "/me" => new AppMeResponse(Account, new AppDeviceInfo("d1", "iPhone", DateTimeOffset.UnixEpoch)),
                "/household" => new AppHouseholdResponse(Account, [Alex, Robin], [new CookingGroup("g1", "Paar", ["p-alex", "p-robin"], IsDefault: true)]),
                "/stored-recipes" => new AppStoredRecipesResponse(string.Join(',', Recipes.Select(r => r.Recipe.Id)), Recipes),
                "/recipes/sync" => new AppRecipeSyncResponse([], [0]),
                "/shopping-list" => new AppShoppingListResponse("1", null, []),
                "/week-plan" => new AppWeekPlanResponse(new(2026, 12, 22), new(2027, 1, 4), []),
                "/diary" => new AppDiaryResponse([], []),
                _ => null,
            };
            var status = path == Broken ? HttpStatusCode.InternalServerError : HttpStatusCode.OK;
            if (Refuses)
            {
                status = HttpStatusCode.Unauthorized;
            }

            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(JsonSerializer.Serialize(answer, AppApiContract.JsonOptions), Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-DAO-Api", "1");
            return Task.FromResult(response);
        }
    }

    private sealed class NoDialog : IPasskeyDialog
    {
        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) => throw new NotSupportedException();
    }

    private sealed class Safe : ISecretStore
    {
        public string? Content { get; set; }

        public bool Unreadable { get; set; }

        public Task<string?> ReadAsync() => Unreadable ? throw new SecretUnreadableException() : Task.FromResult(Content);

        public Task WriteAsync(string secret)
        {
            Content = secret;
            return Task.CompletedTask;
        }

        public void Clear() => Content = null;
    }
}
