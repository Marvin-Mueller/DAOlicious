using System.Text.Json;
using DAOlicious.App.Core;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Api;
using DAOlicious.Web.Household;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>What the app's pages see of the household (18c-4d) as sign-in and connection come and go, against the real server.</summary>
public sealed class HouseholdSyncTests : IAsyncDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-householdsync-" + Guid.NewGuid().ToString("N"));
    private readonly DeviceTestServer _server;
    private readonly DeviceNetwork _network = new();
    private readonly Safe _safe = new();
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly HouseholdSync _household;
    private readonly Clock _time = new();
    private string? _device;

    public HouseholdSyncTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _server = new DeviceTestServer(_dir, new FakeRecipeQuery());
        var api = new AppApiClient(_server.CreateDefaultClient(_network));
        _session = new AppSession(api, new NoDialog(), _safe, "iPhone");
        _data = new DeviceData(Path.Combine(_dir, "device.db"), api, _time);
        _household = new HouseholdSync(_session, _data);
        _ = Home.ShoppingList.AddOwn("Brot", "alex");
    }

    private HouseholdStores Home => _server.Services.GetRequiredService<HouseholdRegistry>().Home;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _household.Dispose();
        _session.Dispose();
        _data.Dispose();
        _network.Dispose();
        await _server.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task SigningIn_LoadsTheList_AndATickReachesTheServer()
    {
        Assert.Null(_household.Data);

        await SignInAsync("alex");
        var line = Assert.Single(_household.Data!.ShoppingList()!.Lines);
        await _household.ChangeAsync(data => data.Tick(line.Key, done: true));

        Assert.True(Assert.Single(Home.ShoppingList.GetAll()).Done);
        Assert.False(_household.Data.HasWaiting);
        Assert.Null(_household.Problem);
    }

    [Fact]
    public async Task WithoutAConnection_AChangeCountsAtOnce_AndGoesWithTheNextRefresh()
    {
        await SignInAsync("alex");
        _network.Offline = true;
        List<bool> seen = [];
        _household.Changed += (_, _) => seen.Add(_household.Data!.ShoppingList()!.Lines.Any(l => l is { Name: "Brot", Done: true }));

        await _household.ChangeAsync(data => data.Tick("BROT", done: true));
        await _household.ChangeAsync(data => data.AddLine("Reis"));

        Assert.True(seen[0]);
        Assert.Equal(AppApiFailure.Offline, _household.Problem);
        Assert.True(_household.Data!.HasWaiting);

        _network.Offline = false;
        await _household.RefreshAsync();

        Assert.Null(_household.Problem);
        Assert.False(_household.Data.HasWaiting);
        Assert.Equal([("Brot", true), ("Reis", false)], Home.ShoppingList.GetAll().Select(e => (e.Name, e.Done)).Order());
    }

    [Fact]
    public async Task ARevokedToken_EndsTheSession_AndTheNextAccountNeverSeesTheOldData()
    {
        await SignInAsync("alex");
        Accounts.RevokeDevice("alex", _device!);

        await _household.RefreshAsync();

        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.Null(_household.Data);

        Keep("sam");
        _network.Offline = true;
        await _session.RestoreAsync();
        Assert.Equal(AppSessionState.SignedIn, _session.State);
        Assert.Null(_household.Data);
        await _household.ChangeAsync(_ => Assert.Fail("Changed another account's data."));

        _network.Offline = false;
        await _household.RefreshAsync();
        Assert.NotNull(_household.Data);
    }

    [Fact]
    public async Task SigningOut_SendsWhatWaits_AndClearsTheDevice()
    {
        await SignInAsync("alex");
        _network.Offline = true;
        await _household.ChangeAsync(data => data.AddLine("Reis"));
        Assert.Equal(SignOutOutcome.Unreachable, await _household.SignOutAsync());
        Assert.NotNull(_household.Data);

        _network.Offline = false;
        Assert.Equal(SignOutOutcome.Done, await _household.SignOutAsync());

        Assert.Contains(Home.ShoppingList.GetAll(), e => e.Name == "Reis");
        Assert.Null(_household.Data);
        Assert.Null(_data.AccountId);
        Assert.Null(_data.ShoppingList());
    }

    [Fact]
    public async Task SigningOut_AsksBeforeLosingChangesTheServerDoesNotTake()
    {
        await SignInAsync("alex");
        _network.Broken = "/shopping-list/sync";
        await _household.ChangeAsync(data => data.AddLine("Reis"));

        Assert.Equal(SignOutOutcome.ChangesWait, await _household.SignOutAsync());
        Assert.True(_household.Data!.HasWaiting);

        Assert.Equal(SignOutOutcome.Done, await _household.SignOutAsync(loseChanges: true));
        Assert.False(_data.HasWaiting);
        Assert.DoesNotContain(Home.ShoppingList.GetAll(), e => e.Name == "Reis");
    }

    [Fact]
    public async Task SigningOut_SaysWhenTheServerFailed_WhateverTheLastSyncSaid()
    {
        await SignInAsync("alex");
        _network.Broken = "/sign-out";
        Assert.Equal(SignOutOutcome.ServerFailed, await _household.SignOutAsync());
        Assert.NotNull(_household.Data);

        _network.Offline = true;
        Assert.Equal(SignOutOutcome.Unreachable, await _household.SignOutAsync());
    }

    [Fact]
    public async Task SigningOutAnyway_StillSendsFirst_InCaseTheServerTakesTheChangesNow()
    {
        await SignInAsync("alex");
        _network.Broken = "/shopping-list/sync";
        await _household.ChangeAsync(data => data.AddLine("Reis"));
        Assert.Equal(SignOutOutcome.ChangesWait, await _household.SignOutAsync());

        _network.Broken = null;
        Assert.Equal(SignOutOutcome.Done, await _household.SignOutAsync(loseChanges: true));

        Assert.Contains(Home.ShoppingList.GetAll(), e => e.Name == "Reis");
    }

    [Fact]
    public async Task SigningOut_AfterTheTokenWasRevoked_KeepsTheChangesForTheNextSignIn()
    {
        await SignInAsync("alex");
        _network.Offline = true;
        await _household.ChangeAsync(data => data.AddLine("Reis"));
        Accounts.RevokeDevice("alex", _device!);
        _network.Offline = false;

        Assert.Equal(SignOutOutcome.ChangesKept, await _household.SignOutAsync());
        Assert.Equal(AppSessionState.SignedOut, _session.State);
        Assert.True(_data.HasWaiting);

        SignInAgain("alex");
        await _session.RestoreAsync();
        await _household.RefreshAsync();

        Assert.Contains(Home.ShoppingList.GetAll(), e => e.Name == "Reis");
        Assert.False(_data.HasWaiting);
    }

    [Fact]
    public async Task TheList_ShowsBeforeTheRecipesAreLoaded()
    {
        var shownBeforeRecipes = false;
        var shown = false;
        _household.Changed += (_, _) => shown |= _household.Data?.ShoppingList() is not null;
        _network.OnRequest = path => shownBeforeRecipes |= path.EndsWith("/stored-recipes", StringComparison.Ordinal) && shown;

        await SignInAsync("alex");

        Assert.True(shownBeforeRecipes);
    }

    [Fact]
    public async Task ComingBack_LoadsTheListAgain_ButRecipesOnlyWhenOld()
    {
        await SignInAsync("alex");
        _network.Requests.Clear();

        await _household.RefreshAsync(recipesOnlyWhenOld: true);
        Assert.Contains(_network.Requests, IsList);
        Assert.DoesNotContain(_network.Requests, IsRecipes);

        _time.Now += TimeSpan.FromHours(1);
        await _household.RefreshAsync(recipesOnlyWhenOld: true);
        _ = Assert.Single(_network.Requests, IsRecipes);

        await _household.RefreshAsync();
        Assert.Equal(2, _network.Requests.Count(IsRecipes));
    }

    private static bool IsList(string path) => path.EndsWith("/shopping-list", StringComparison.Ordinal);

    private static bool IsRecipes(string path) => path.EndsWith("/stored-recipes", StringComparison.Ordinal);

    private AccountStore Accounts => _server.Services.GetRequiredService<AccountStore>();

    /// <summary>Starts the app with a kept sign-in and waits for the first load.</summary>
    private async Task SignInAsync(string account)
    {
        Keep(account);
        await _session.RestoreAsync();
        await _household.RefreshAsync();
    }

    private void Keep(string id)
    {
        Assert.True(Accounts.TryCreate(new Account { Id = id, Name = id, SecurityStamp = "s1", CreatedAt = DateTimeOffset.UnixEpoch }));
        SignInAgain(id);
    }

    /// <summary>Another token for an account that exists.</summary>
    private void SignInAgain(string id)
    {
        var (token, device) = Accounts.CreateDeviceToken(id, "iPhone")!.Value;
        _device = device.Id;
        _safe.Content = JsonSerializer.Serialize(new { token, account = new AppAccountInfo(id, id, PersonId: null) }, AppApiContract.JsonOptions);
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now { get; set; } = TimeSpan.FromHours(5);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }

    private sealed class Safe : ISecretStore
    {
        public string? Content { get; set; }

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
}
