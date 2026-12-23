using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core.Tests;

/// <summary>Meals of the own diary in the phone's health app: added, taken out, and gone with their entry.</summary>
public sealed class HealthLogTests : IDisposable
{
    private static readonly DiaryEntry Soup = Meal("m1", "p1");

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"dao-health-{Guid.NewGuid():N}.db");
    private readonly Server _server = new();
    private readonly Phone _phone = new();
    private readonly HttpClient _http;
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private readonly HouseholdSync _household;
    private readonly Clock _clock = new();
    private readonly HealthLog _health;

    public HealthLogTests()
    {
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://example.invalid") };
        var api = new AppApiClient(_http);
        _session = new AppSession(api, new NoDialog(), new Kept(), "iPhone");
        _data = new DeviceData(_path, api);
        _household = new HouseholdSync(_session, _data);
        _health = new HealthLog(_phone, _household, _clock);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _health.Dispose();
        _household.Dispose();
        _data.Dispose();
        _session.Dispose();
        _http.Dispose();
        _server.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task AMeal_IsAddedAndTakenOutAgain()
    {
        await StartAsync();

        Assert.Equal(HealthWrite.Done, await _health.ChangeAsync(Soup, add: true));
        Assert.Equal(["m1"], _health.Added());
        Assert.Equal(480m, _phone.Meals["m1"].SodiumMg);

        Assert.Equal(HealthWrite.Done, await _health.ChangeAsync(Soup, add: false));
        Assert.Empty(_health.Added());
        Assert.Empty(_phone.Meals);
    }

    [Theory]
    [InlineData(HealthWrite.Refused)]
    [InlineData(HealthWrite.Failed)]
    public async Task WhatThePhoneDidNotTake_IsNotNotedAsAdded(HealthWrite answer)
    {
        await StartAsync();
        _phone.Answer = answer;

        Assert.Equal(answer, await _health.ChangeAsync(Soup, add: true));
        Assert.Empty(_health.Added());
    }

    [Fact]
    public async Task SomeoneElsesMeal_AndAMealWithoutValues_NeverReachThePhone()
    {
        await StartAsync();

        Assert.Equal(HealthWrite.Failed, await _health.ChangeAsync(Meal("m2", "p2"), add: true));
        Assert.Equal(HealthWrite.Failed, await _health.ChangeAsync(Soup with { Nutrition = null }, add: true));
        Assert.Empty(_phone.Meals);
    }

    [Fact]
    public async Task ADeletedEntry_LeavesTheHealthAppToo_AndIsTriedAgainAfterAFailure()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);
        await _health.TidyAsync();
        Assert.Equal(["m1"], _health.Added());

        // Deleted on another device, while this one does not let the app write.
        _phone.Answer = HealthWrite.Refused;
        _server.Entries = [];
        await _household.RefreshAsync();
        await _health.TidyAsync();
        Assert.Equal(["m1"], _health.Added());

        _phone.Answer = HealthWrite.Done;
        await _health.TidyAsync();
        Assert.Empty(_health.Added());
        Assert.Empty(_phone.Meals);
    }

    [Fact]
    public async Task ADiaryThatIsNoLongerShared_IsNoDeletion()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);

        (_server.Entries, _server.People) = ([], [new("p2", "Robin")]);
        await _household.RefreshAsync();
        await _health.TidyAsync();

        Assert.Equal(["m1"], _health.Added());
        _ = Assert.Single(_phone.Meals);
    }

    [Fact]
    public async Task AnEntryTooOldForTheDiary_LeavesTheMealInTheHealthApp()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);

        // The server dropped it on its own; its clock may run ahead of the phone's.
        _clock.Now = Soup.At.AddDays(DiaryEntry.KeepDays - 1);
        _server.Entries = [];
        await _household.RefreshAsync();
        await _health.TidyAsync();

        _ = Assert.Single(_phone.Meals);
        Assert.Empty(_health.Added());
        Assert.Empty(_data.HealthNotes());
    }

    [Fact]
    public async Task AnOldEntryStillInTheDiary_StaysNoted()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);

        _clock.Now = Soup.At.AddDays(DiaryEntry.KeepDays + 100);
        await _health.TidyAsync();

        Assert.Equal(["m1"], _health.Added());
    }

    [Fact]
    public async Task DeletedBeforeTheLogExisted_LeavesAsSoonAsItDoes()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);
        _health.Dispose();
        _server.Entries = [];
        await _household.RefreshAsync();
        _ = Assert.Single(_phone.Meals);

        using var next = new HealthLog(_phone, _household, _clock);
        await _phone.Removed.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Empty(_phone.Meals);
    }

    [Fact]
    public async Task AnAccountLinkedToSomeoneElse_KeepsTheFormerPersonsMeals()
    {
        await StartAsync();
        _ = await _health.ChangeAsync(Soup, add: true);

        (_server.PersonId, _server.Entries, _server.People) = ("p2", [Meal("m2", "p2")], [new("p2", "Robin")]);
        await _household.RefreshAsync();
        await _health.TidyAsync();

        _ = Assert.Single(_phone.Meals);
        Assert.Equal(["m1"], _health.Added());
    }

    [Fact]
    public async Task SignedOutWhileThePhoneAsks_WritesAndNotesNothing()
    {
        await StartAsync();
        _phone.WhileAsking = async () => Assert.Equal(SignOutOutcome.Done, await _household.SignOutAsync());

        Assert.Equal(HealthWrite.Failed, await _health.ChangeAsync(Soup, add: true));

        Assert.Empty(_phone.Meals);
        Assert.Empty(_data.HealthNotes());
    }

    [Fact]
    public async Task ANote_NeverLandsInAnotherAccountsFile()
    {
        await StartAsync();
        var note = new HealthNote("m1", "p1", Soup.At, []);

        Assert.False(_data.NoteHealth("a2", note));
        Assert.True(_data.NoteHealth("a1", note));
        _ = Assert.Single(_data.HealthNotes());
    }

    [Fact]
    public async Task AnAppThatEndsWhileWriting_StillTakesTheMealOutWithItsEntry()
    {
        await StartAsync();
        _phone.AfterWriting = () => throw new OperationCanceledException();
        _ = await Assert.ThrowsAsync<OperationCanceledException>(() => _health.ChangeAsync(Soup, add: true));
        _ = Assert.Single(_phone.Meals);
        Assert.Empty(_health.Added());

        _server.Entries = [];
        await _household.RefreshAsync();
        await _health.TidyAsync();

        Assert.Empty(_phone.Meals);
        Assert.Empty(_data.HealthNotes());
    }

    [Fact]
    public async Task AStorageFailure_IsAFailure_AndWritesNothing()
    {
        await StartAsync();
        await using (var db = new SqliteConnection($"Data Source={_path}"))
        {
            await db.OpenAsync();
            await using var full = db.CreateCommand();
            full.CommandText = "CREATE TRIGGER full BEFORE INSERT ON state WHEN NEW.name = 'health' BEGIN SELECT RAISE(ABORT, 'full'); END";
            _ = await full.ExecuteNonQueryAsync();
        }

        Assert.Equal(HealthWrite.Failed, await _health.ChangeAsync(Soup, add: true));
        Assert.Empty(_phone.Meals);
    }

    [Fact]
    public async Task RemovingAMeal_NamesEveryValueEverWrittenForIt()
    {
        await StartAsync();
        _phone.Allowed = ["energy", "salt"];
        _ = await _health.ChangeAsync(Soup, add: true);
        _phone.Allowed = ["salt", "fat"];
        _ = await _health.ChangeAsync(Soup, add: true);

        _phone.Answer = HealthWrite.Refused;
        Assert.Equal(HealthWrite.Refused, await _health.ChangeAsync(Soup, add: false));
        Assert.Equal(["m1"], _health.Added());

        Assert.Equal(["energy", "fat", "salt"], _phone.AskedToRemove.Order());
    }

    private static DiaryEntry Meal(string id, string person) =>
        new(id, person, DateTimeOffset.UnixEpoch, DiaryKind.Meal, Title: "Suppe", Nutrition: new(Nutrients.Zero with { Salt = 1.2m }));

    private async Task StartAsync()
    {
        await _session.RestoreAsync();
        await _household.RefreshAsync();
    }

    private sealed class Phone : IHealthStore
    {
        public Dictionary<string, HealthMeal> Meals { get; } = [];

        public HealthWrite Answer { get; set; }

        public HealthApp App => HealthApp.AppleHealth;

        /// <summary>The values the person allows.</summary>
        public IReadOnlyList<string> Allowed { get; set; } = [];

        public IReadOnlyList<string> AskedToRemove { get; private set; } = [];

        public Func<Task> WhileAsking { get; set; } = () => Task.CompletedTask;

        public Action AfterWriting { get; set; } = () => { };

        public TaskCompletionSource Removed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<(HealthWrite Answer, IReadOnlyList<string> Values)> AskAsync()
        {
            await WhileAsking();
            return (Answer == HealthWrite.Refused ? Answer : HealthWrite.Done, Allowed);
        }

        public Task<HealthWrite> WriteAsync(HealthMeal meal, IReadOnlyList<string> values) => Do(() =>
        {
            Meals[meal.EntryId] = meal;
            AfterWriting();
        });

        public Task<HealthWrite> RemoveAsync(string entryId, IReadOnlyList<string> values)
        {
            AskedToRemove = values;
            return Do(() =>
            {
                _ = Meals.Remove(entryId);
                _ = Removed.TrySetResult();
            });
        }

        private Task<HealthWrite> Do(Action change)
        {
            if (Answer == HealthWrite.Done)
            {
                change();
            }

            return Task.FromResult(Answer);
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Soup.At.AddDays(1);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Kept : ISecretStore
    {
        public Task<string?> ReadAsync() => Task.FromResult<string?>("""{"token":"t","account":{"id":"a1","name":"Alex","personId":"p1"}}""");

        public Task WriteAsync(string secret) => Task.CompletedTask;

        public void Clear()
        {
        }
    }

    private sealed class NoDialog : IPasskeyDialog
    {
        public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) => Task.FromResult("{}");
    }

    private sealed class Server : HttpMessageHandler
    {
        private AppAccountInfo Account => new("a1", "Alex", PersonId);

        public string PersonId { get; set; } = "p1";

        public IReadOnlyList<DiaryEntry> Entries { get; set; } = [Soup, Meal("m2", "p2")];

        public IReadOnlyList<AppDiaryPerson> People { get; set; } = [new("p1", "Alex"), new("p2", "Robin")];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            object? answer = request.RequestUri!.AbsolutePath[AppApiContract.Prefix.Length..] switch
            {
                "/me" => new AppMeResponse(Account, new AppDeviceInfo("d1", "iPhone", DateTimeOffset.UnixEpoch)),
                "/household" => new AppHouseholdResponse(Account, [], []),
                "/stored-recipes" => new AppStoredRecipesResponse("1", []),
                "/shopping-list" => new AppShoppingListResponse("1", null, []),
                "/week-plan" => new AppWeekPlanResponse(default, default, []),
                "/diary" => new AppDiaryResponse(People, Entries),
                _ => null,
            };
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(answer, AppApiContract.JsonOptions), Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-DAO-Api", "1");
            return Task.FromResult(response);
        }
    }

    [Fact]
    public void ValuesEstimatedFromAPhoto_AreNoHealthMeal()
    {
        var values = Soup.Nutrition!;

        Assert.NotNull(HealthMeal.Of(Soup));
        Assert.Null(HealthMeal.Of(Soup with { Nutrition = values with { Estimate = new NutrientSpan(values.Values, values.Values) } }));
    }
}
