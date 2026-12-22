using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core.Tests;

/// <summary>The household follows the sign-in, and "Today for" lives on the device until the next morning.</summary>
public sealed class HouseholdKeeperTests : IDisposable
{
    private static readonly IntoleranceSettings Histamine = new(HistamineActive: true, LactoseActive: false, AssumeFresh: true);
    private static readonly IntoleranceSettings Nothing = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-keeper-" + Guid.NewGuid().ToString("N"));
    private readonly Clock _clock = new() { Now = new DateTimeOffset(2026, 12, 22, 20, 0, 0, TimeSpan.Zero) };
    private readonly Safe _safe = new();
    private readonly Server _server = new();
    private readonly HttpClient _http;
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly HouseholdKeeper _keeper;

    public HouseholdKeeperTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://dao.test/") };
        var api = new AppApiClient(_http);
        _session = new AppSession(api, new NoDialog(), _safe, "iPhone");
        _data = new DeviceData(Path.Combine(_dir, "household.db"), api, _clock);
        _keeper = new HouseholdKeeper(_data, _session);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _keeper.Dispose();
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
        Assert.False(_keeper.Syncing);
    }

    [Fact]
    public async Task ATapInTodayFor_SaysWhetherAVerdictChanged()
    {
        await StartAsync();

        Assert.False(_keeper.Choose("guests", "plus"));
        Assert.True(_keeper.Choose("person", "p-luca"));
        Assert.Equal("p-kim", _data.Today()!.Party.Key);
        Assert.Equal(1, _data.Today()!.Guests);

        // The last person stays.
        Assert.False(_keeper.Choose("person", "p-kim"));
        Assert.Equal("p-kim", _data.Today()!.Party.Key);

        Assert.True(_keeper.Choose("group", "g1"));
        Assert.Equal("g1", _data.Today()!.Party.Key);
        Assert.False(_keeper.Choose("all", "1"));
        Assert.True(_data.Today()!.Party.IsEveryone);
    }

    [Fact]
    public async Task TheChoiceEndsAtFourInTheMorning()
    {
        await StartAsync();
        _ = _keeper.Choose("person", "p-luca");
        _ = _keeper.Choose("guests", "plus");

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
        _ = _keeper.Choose("person", "p-luca");

        Assert.True(await _session.SignOutAsync());
        await UntilAsync(() => _data.Today() is null);

        Assert.Empty(_data.Recipes());
    }

    [Fact]
    public async Task ATokenTheServerRefuses_EndsTheSessionAndDeletesTheHousehold()
    {
        await StartAsync();
        _server.Refuses = true;

        await _keeper.SyncAsync();
        await UntilAsync(() => _data.Today() is null);

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_safe.Content);
    }

    [Fact]
    public async Task WithoutAConnection_TheHouseholdStaysAndTheReasonIsKnown()
    {
        await StartAsync();
        _server.Offline = true;

        await _keeper.SyncAsync();

        Assert.Equal(AppApiFailure.Offline, _keeper.Failure);
        Assert.Equal(2, _data.Recipes().Count);
    }

    private async Task StartAsync()
    {
        await _session.RestoreAsync();
        await UntilAsync(() => _data.Recipes().Count > 0 && !_keeper.Syncing);
    }

    /// <summary>The keeper follows the session in the background.</summary>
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

    private sealed class NoDialog : IPasskeyDialog
    {
        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) => throw new NotSupportedException();
    }

    private sealed class Server : HttpMessageHandler
    {
        private static readonly AppAccountInfo Alex = new("a1", "Alex", "p-luca");

        public bool Offline { get; set; }

        public bool Refuses { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Offline)
            {
                throw new HttpRequestException("offline");
            }

            object? body = request.RequestUri!.AbsolutePath switch
            {
                "/api/app/v1/me" => new AppMeResponse(Alex, new AppDeviceInfo("d1", "iPhone", DateTimeOffset.UnixEpoch)),
                "/api/app/v1/household" => new AppHouseholdResponse(
                    Alex,
                    [new("p-luca", "Luca", Histamine), new("p-kim", "Kim", Nothing)],
                    [new CookingGroup("g1", "Haushalt", ["p-luca", "p-kim"], IsDefault: true)]),
                "/api/app/v1/stored-recipes" => new AppStoredRecipesResponse("v1", [Recipe("r1", "Shakshuka", "Tomate"), Recipe("r2", "Hirse", null)]),
                "/api/app/v1/sign-out" => new { },
                _ => null,
            };
            var status = body is null ? HttpStatusCode.InternalServerError : HttpStatusCode.OK;
            var answer = new HttpResponseMessage(Refuses ? HttpStatusCode.Unauthorized : status)
            {
                Content = new StringContent(JsonSerializer.Serialize(body, AppApiContract.JsonOptions), Encoding.UTF8, "application/json"),
            };
            answer.Headers.Add("X-DAO-Api", "1");
            return Task.FromResult(answer);
        }

        private static AppStoredRecipe Recipe(string id, string title, string? avoid) => new(
            new RecipeDetail(id, title, "https://example.org/" + id, Verdict.Green, HasUnfixableCore: false, [],
                avoid is null ? [] : [new FlaggedIngredientDto(avoid, "defining", "Avoid", [], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null)],
                []),
            "2026-12-01");
    }
}
