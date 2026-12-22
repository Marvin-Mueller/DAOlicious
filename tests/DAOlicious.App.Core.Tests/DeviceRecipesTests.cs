using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core.Tests;

/// <summary>What the app's recipe screens read: samples before a sign-in, then the household's recipes rated for its party.</summary>
public sealed class DeviceRecipesTests : IDisposable
{
    private static readonly IntoleranceSettings Lactose = new(HistamineActive: false, LactoseActive: true, AssumeFresh: true);
    private static readonly PersonProfile Alex = new("p-alex", "Alex", IntoleranceSettings.Default with { HistamineActive = false, LactoseActive = false });
    private static readonly PersonProfile Robin = new("p-robin", "Robin", Lactose);
    private static readonly AppAccountInfo Account = new("a1", "Alex", "p-alex");

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-devicerecipes-").FullName;
    private readonly Server _server = new();
    private readonly Safe _safe = new();
    private readonly HttpClient _http;
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly DeviceRecipes _recipes;

    public DeviceRecipesTests()
    {
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://dao.test/") };
        var client = new AppApiClient(_http);
        _session = new AppSession(client, new NoDialog(), _safe, "iPhone");
        _data = new DeviceData(Path.Combine(_dir, "household.db"), client);
        _recipes = new DeviceRecipes(_session, _data, new SampleRecipes([new(Recipe("s1", "Beispiel"), null)], Robin));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _recipes.Dispose();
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
        await _recipes.RefreshAsync();

        Assert.Equal(["Beispiel"], _recipes.List()!.Select(r => r.Title));
        Assert.Equal(Verdict.Yellow, _recipes.Find("s1")!.Recipe.Verdict);
        Assert.Empty(_server.Paths);
    }

    [Fact]
    public async Task SignedInTheHouseholdsRecipesShow_RatedAndScaledForItsParty()
    {
        await SignInAsync();

        Assert.Null(_recipes.Problem);
        Assert.Equal([("r1", Verdict.Yellow)], _recipes.List()!.Select(r => (r.Id, r.Verdict)));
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
    public async Task RedRecipesStayOutOfTheListButOpen()
    {
        _server.Recipes = [new(Recipe("r2", "Shakshuka", core: true), null)];
        await SignInAsync();

        Assert.Empty(_recipes.List()!);
        Assert.Equal(Verdict.Red, _recipes.Find("r2")!.Recipe.Verdict);
    }

    [Fact]
    public async Task WithoutAConnectionTheListWaitsAndSaysWhy_ThenArrives()
    {
        _server.Offline = true;
        await SignInAsync();
        Assert.Null(_recipes.List());
        Assert.Equal(AppApiFailure.Offline, _recipes.Problem);

        _server.Offline = false;
        await _recipes.RefreshAsync();
        Assert.NotNull(_recipes.List());

        _server.Offline = true;
        await _recipes.RefreshAsync();
        Assert.NotNull(_recipes.List());
    }

    [Fact]
    public async Task SigningOutDeletesTheHouseholdFromTheDevice()
    {
        await SignInAsync();

        Assert.True(await _session.SignOutAsync());
        await _recipes.Following;

        Assert.Null(_data.Household);
        Assert.Empty(_data.Recipes());
        Assert.Equal(["Beispiel"], _recipes.List()!.Select(r => r.Title));
    }

    [Fact]
    public async Task ATokenTheServerEndedSignsOutAndDeletesToo()
    {
        await SignInAsync();
        _server.Refuses = true;

        await _recipes.RefreshAsync();
        await _recipes.Following;

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_data.Household);
    }

    [Fact]
    public async Task AStartWithoutAKeptSignIn_DeletesWhatAnEarlierOneLeft()
    {
        await LeaveAHouseholdBehindAsync();

        await _session.RestoreAsync();
        await _recipes.Following;

        Assert.Null(_data.Household);
        Assert.Null(_data.AccountId);
    }

    [Fact]
    public async Task ASafeThatCannotBeRead_HidesTheHouseholdButKeepsIt()
    {
        await LeaveAHouseholdBehindAsync();
        _safe.Unreadable = true;

        await _session.RestoreAsync();
        await _recipes.Following;

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Equal(["Beispiel"], _recipes.List()!.Select(r => r.Title));
        Assert.NotNull(_data.Household);

        _safe.Unreadable = false;
        _server.Offline = true;
        await SignInAsync();
        Assert.Equal(["r1"], _recipes.List()!.Select(r => r.Id));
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
        await _recipes.RefreshAsync();
        Assert.Null(_recipes.List());
        Assert.Equal((DeviceRecipesState.Failed, AppApiFailure.Offline), (_recipes.State, _recipes.Problem));

        _server.Offline = false;
        await _recipes.RefreshAsync();
        Assert.Equal(["r1"], _recipes.List()!.Select(r => r.Id));
        Assert.Equal(DeviceRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task TheListIsSortedByTheVerdictForTheParty_ThenByTitle()
    {
        _server.Recipes =
        [
            new(Recipe("y2", "Zucchinirahm"), null),
            new(Recipe("y1", "Apfelrahm"), null),
            new(Recipe("g1", "Kartoffeln") with { Flags = [] }, null),
        ];
        await SignInAsync();

        Assert.Equal(["g1", "y1", "y2"], _recipes.List()!.Select(r => r.Id));
    }

    [Fact]
    public async Task AnotherAccountNeverSeesWhatTheDeviceStillHolds()
    {
        await LeaveAHouseholdBehindAsync();
        _server.Offline = true;

        await SignInAsync(new AppAccountInfo("a2", "Kim", "p-kim"));

        Assert.NotNull(_data.Household);
        Assert.Null(_recipes.List());
        Assert.Null(_recipes.Find("r1"));
        Assert.Equal(DeviceRecipesState.Failed, _recipes.State);
    }

    [Fact]
    public async Task UntilTheSignInIsRead_NothingShows()
    {
        Assert.Equal(DeviceRecipesState.Loading, _recipes.State);
        Assert.Null(_recipes.List());
        Assert.Null(_recipes.Find("s1"));

        await _session.RestoreAsync();
        Assert.Equal(DeviceRecipesState.Ready, _recipes.State);
    }

    [Fact]
    public async Task WhenOnlyTheRecipesFail_TheListDoesNotClaimThereAreNone()
    {
        _server.Broken = "/stored-recipes";
        await SignInAsync();

        Assert.NotNull(_data.Household);
        Assert.Null(_recipes.List());
        Assert.Equal((DeviceRecipesState.Failed, AppApiFailure.ServerError), (_recipes.State, _recipes.Problem));

        List<DeviceRecipesState> seen = [];
        _recipes.Changed += (_, _) => seen.Add(_recipes.State);
        _server.Broken = null;
        await _recipes.RefreshAsync();
        Assert.Equal([DeviceRecipesState.Loading, DeviceRecipesState.Ready], seen);
    }

    [Fact]
    public async Task NoRecipesAndNoneThatFits_AreTwoThings()
    {
        _server.Recipes = [];
        await SignInAsync();
        Assert.Empty(_recipes.List()!);
        Assert.Equal(DeviceRecipesState.Empty, _recipes.State);

        _server.Recipes = [new(Recipe("r2", "Shakshuka", core: true), null)];
        await _recipes.RefreshAsync();
        Assert.Empty(_recipes.List()!);
        Assert.Equal(DeviceRecipesState.Ready, _recipes.State);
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
        await _recipes.Following;
    }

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
                "/stored-recipes" => new AppStoredRecipesResponse("v1", Recipes),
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
