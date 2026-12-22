using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core.Tests;

/// <summary>The household follows the sign-in, and "Today for" lives on the device until the next morning.</summary>
public sealed class HouseholdFollowsSignInTests : IDisposable
{
    private static readonly IntoleranceSettings Histamine = new(HistamineActive: true, LactoseActive: false, AssumeFresh: true);
    private static readonly IntoleranceSettings Nothing = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-household-" + Guid.NewGuid().ToString("N"));
    private readonly Clock _clock = new() { Now = new DateTimeOffset(2026, 12, 22, 20, 0, 0, TimeSpan.Zero) };
    private readonly Safe _safe = new();
    private readonly Server _server = new();
    private readonly HttpClient _http;
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly HouseholdSync _household;

    public HouseholdFollowsSignInTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://dao.test/") };
        var api = new AppApiClient(_http);
        _session = new AppSession(api, new Dialog(), _safe, "iPhone");
        _data = new DeviceData(Path.Combine(_dir, "household.db"), api, _clock);
        _household = new HouseholdSync(_session, _data);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _household.Dispose();
        _data.Dispose();
        _session.Dispose();
        _http.Dispose();
        _server.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task SomeoneSignedIn_HasTheHouseholdOnTheDevice()
    {
        await StartAsync();

        var today = _data.Today()!;
        Assert.Equal("g1", today.Party.Key);
        Assert.Equal(0, today.Guests);
        Assert.Equal([Verdict.Red, Verdict.Green], _data.RecipesFor(today.Party).Select(r => r.Verdict));
        Assert.False(_household.Syncing);
    }

    [Fact]
    public async Task ATapInTodayFor_SaysWhetherAVerdictChanged()
    {
        await StartAsync();

        Assert.False(_household.Choose("guests", "plus"));
        Assert.True(_household.Choose("person", "p-luca"));
        Assert.Equal("p-kim", _data.Today()!.Party.Key);
        Assert.Equal(1, _data.Today()!.Guests);

        // The last person stays.
        Assert.False(_household.Choose("person", "p-kim"));
        Assert.Equal("p-kim", _data.Today()!.Party.Key);

        Assert.True(_household.Choose("group", "g1"));
        Assert.Equal("g1", _data.Today()!.Party.Key);
        Assert.False(_household.Choose("all", "1"));
        Assert.True(_data.Today()!.Party.IsEveryone);
    }

    [Fact]
    public async Task TheChoiceEndsAtFourInTheMorning()
    {
        await StartAsync();
        _ = _household.Choose("person", "p-luca");
        _ = _household.Choose("guests", "plus");

        _clock.Now = new DateTimeOffset(2026, 12, 23, 3, 59, 0, TimeSpan.Zero);
        Assert.Equal("p-kim", _data.Today()!.Party.Key);

        _clock.Now = new DateTimeOffset(2026, 12, 23, 4, 0, 0, TimeSpan.Zero);
        Assert.Equal("g1", _data.Today()!.Party.Key);
        Assert.Equal(0, _data.Today()!.Guests);
    }

    [Fact]
    public async Task SigningOut_DeletesTheHouseholdAndTheChoice()
    {
        await StartAsync();
        _ = _household.Choose("person", "p-luca");

        Assert.Null(await _session.SignOutAsync());
        await UntilAsync(() => _data.Today() is null);

        Assert.Empty(_data.Recipes());
    }

    [Fact]
    public async Task ATokenTheServerRefuses_EndsTheSessionAndDeletesTheHousehold()
    {
        await StartAsync();
        _server.Refuses = true;

        await _household.RefreshAsync();
        await UntilAsync(() => _data.Today() is null);

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_safe.Content);
    }

    [Fact]
    public async Task WithoutAConnection_TheHouseholdStaysAndTheReasonIsKnown()
    {
        await StartAsync();
        _server.Offline = true;

        await _household.RefreshAsync();

        Assert.Equal(AppApiFailure.Offline, _household.Problem);
        Assert.Equal(2, _data.Recipes().Count);
    }

    /// <summary>A slow download of the first account is still running when the second one signs in.</summary>
    [Fact]
    public async Task AfterAQuickAccountChange_NobodySeesTheFirstHousehold()
    {
        await StartAsync();
        Assert.NotNull(_household.Data);
        var hold = new TaskCompletionSource();
        _server.Hold = hold.Task;
        var slow = _household.RefreshAsync();

        Assert.Null(await _session.SignOutAsync());
        Assert.Null(_household.Data);
        _server.Account = new("b2", "Robin", "p-kim");
        Assert.Equal(SignInOutcome.Done, await _session.SignInAsync());

        Assert.Equal("a1", _data.AccountId);
        Assert.Null(_household.Data);
        Assert.False(_household.Choose("person", "p-luca"));

        hold.SetResult();
        await slow;
        await UntilAsync(() => _household.Data is not null && !_household.Syncing);
        Assert.Equal("b2", _data.AccountId);
        Assert.Equal(2, _data.Recipes().Count);
    }

    [Fact]
    public async Task AFileThatCannotBeWritten_IsAFailureAndNotACrash()
    {
        await StartAsync();
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "household.db")}"))
        {
            await connection.OpenAsync();
            await using var drop = connection.CreateCommand();
            drop.CommandText = "DROP TABLE state";
            _ = await drop.ExecuteNonQueryAsync();
        }

        await _household.RefreshAsync();

        Assert.Equal(AppApiFailure.ServerError, _household.Problem);
        Assert.False(_household.Syncing);
    }

    private async Task StartAsync()
    {
        await _session.RestoreAsync();
        await UntilAsync(() => _data.Recipes().Count > 0 && !_household.Syncing);
    }

    /// <summary>The household follows the session in the background.</summary>
    private static async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(done());
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Safe : ISecretStore
    {
        public string? Content { get; private set; } = """{"token":"daoapp_kept","account":{"id":"a1","name":"Alex","personId":"p-luca"}}""";

        public Task<string?> ReadAsync() => Task.FromResult(Content);

        public Task WriteAsync(string secret)
        {
            Content = secret;
            return Task.CompletedTask;
        }

        public void Clear() => Content = null;
    }

    private sealed class Dialog : IPasskeyDialog
    {
        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) => Task.FromResult("{}");
    }

    private sealed class Server : HttpMessageHandler
    {
        public AppAccountInfo Account { get; set; } = new("a1", "Alex", "p-luca");

        /// <summary>The recipes only arrive once this is done.</summary>
        public Task Hold { get; set; } = Task.CompletedTask;

        private static readonly AppDeviceInfo Phone = new("d1", "iPhone", DateTimeOffset.UnixEpoch);

        public bool Offline { get; set; }

        public bool Refuses { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Offline)
            {
                throw new HttpRequestException("offline");
            }

            if (request.RequestUri!.AbsolutePath.EndsWith("/stored-recipes", StringComparison.Ordinal))
            {
                await Hold.WaitAsync(cancellationToken);
            }

            object? body = request.RequestUri!.AbsolutePath switch
            {
                "/api/app/v1/me" => new AppMeResponse(Account, Phone),
                "/api/app/v1/household" => new AppHouseholdResponse(
                    Account,
                    [new("p-luca", "Luca", Histamine), new("p-kim", "Kim", Nothing)],
                    [new CookingGroup("g1", "Haushalt", ["p-luca", "p-kim"], IsDefault: true)]),
                "/api/app/v1/stored-recipes" => new AppStoredRecipesResponse("v1", [Recipe("r1", "Shakshuka", "Tomate"), Recipe("r2", "Hirse", null)]),
                "/api/app/v1/sign-out" or "/api/app/v1/sign-in/options" => new { },
                "/api/app/v1/sign-in" => new AppSignInResponse("daoapp_next", Phone, Account),
                _ => null,
            };
            var status = body is null ? HttpStatusCode.InternalServerError : HttpStatusCode.OK;
            var answer = new HttpResponseMessage(Refuses ? HttpStatusCode.Unauthorized : status)
            {
                Content = new StringContent(JsonSerializer.Serialize(body, AppApiContract.JsonOptions), Encoding.UTF8, "application/json"),
            };
            answer.Headers.Add("X-DAO-Api", "1");
            return answer;
        }

        private static AppStoredRecipe Recipe(string id, string title, string? avoid) => new(
            new RecipeDetail(id, title, "https://example.org/" + id, Verdict.Green, HasUnfixableCore: false, [],
                avoid is null ? [] : [new FlaggedIngredientDto(avoid, "defining", "Avoid", [], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null)],
                []),
            "2026-12-01");
    }
}
