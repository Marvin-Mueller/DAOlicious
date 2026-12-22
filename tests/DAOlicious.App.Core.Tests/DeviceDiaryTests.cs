using System.Net;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;
using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core.Tests;

/// <summary>Diary entries made on the device: local times, typed recipe titles, one answer per day.</summary>
public sealed class DeviceDiaryTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"dao-diary-{Guid.NewGuid():N}.db");
    private readonly Server _server = new();
    private readonly HttpClient _http;
    private readonly DeviceData _device;

    public DeviceDiaryTests()
    {
        _http = new HttpClient(_server) { BaseAddress = new Uri("https://example.invalid") };
        _device = new DeviceData(_path, new AppApiClient(_http) { Token = "t" }, new Zurich());
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _device.Dispose();
        _http.Dispose();
        _server.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task Meal_TypedLikeARecipesTitle_CountsAsThatRecipe()
    {
        Assert.Null(await _device.SyncAsync());

        _device.LogMeal("p1", Today.ToDateTime(new(12, 0)), recipeId: null, "suppe");
        _device.LogMeal("p1", Today.ToDateTime(new(11, 0)), recipeId: null, "Käsebrot");
        _device.LogMeal("p1", Today.ToDateTime(new(10, 0)), "r1", "Suppe");

        Assert.Equal([("r1", "Suppe"), (null, "Käsebrot"), ("r1", "Suppe")], _device.Diary()!.Entries.Select(e => (e.RecipeId, e.Title!)));
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.FromHours(1)), _device.Diary()!.Entries[0].At);
    }

    [Fact]
    public async Task WithoutComplaints_IsLoggedOncePerDay_AndNeverNextToComplaints()
    {
        Assert.Null(await _device.SyncAsync());
        _device.LogComplaints("p1", _device.FromLocal(Today.AddDays(-2).ToDateTime(new(20, 0))), Complaints.Headache, 2);

        _device.LogNoComplaints("p1", Today);
        _device.LogNoComplaints("p1", Today);
        _device.LogNoComplaints("p1", Today.AddDays(-1));
        _device.LogNoComplaints("p1", Today.AddDays(-2));
        // Another person's day has an answer of its own.
        _device.LogNoComplaints("p2", Today);

        var good = _device.Diary()!.Entries.Where(e => e.Kind == DiaryKind.NoComplaints).Select(e => (e.PersonId, _device.ToLocal(e.At))).ToHashSet();
        Assert.Equal([("p1", new(2026, 12, 22, 18, 30, 0)), ("p2", new(2026, 12, 22, 18, 30, 0)), ("p1", new(2026, 12, 21, 21, 0, 0))], good);
    }

    [Fact]
    public void FromLocal_IsNeverLaterThanNow_AndSkipsTheMissingHour()
    {
        Assert.Equal(Zurich.Now, _device.FromLocal(Today.ToDateTime(new(23, 0))));
        // 02:30 does not exist on the night the clocks go forward.
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 3, 30, 0, TimeSpan.FromHours(2)), _device.FromLocal(new DateTime(2026, 3, 29, 2, 30, 0)));
    }

    private sealed class Zurich : TimeProvider
    {
        public static DateTimeOffset Now { get; } = new(2026, 12, 22, 17, 30, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Server : HttpMessageHandler
    {
        private static readonly AppAccountInfo Account = new("a1", "Alex", "p1");

        private static readonly RecipeDetail Soup = new("r1", "Suppe", "", Verdict.Green, false, [], [], ["Rühren."], Servings: 4);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            object? answer = request.RequestUri!.AbsolutePath[AppApiContract.Prefix.Length..] switch
            {
                "/me" => new AppMeResponse(Account, new AppDeviceInfo("d1", "iPhone", DateTimeOffset.UnixEpoch)),
                "/household" => new AppHouseholdResponse(Account, [], []),
                "/stored-recipes" => new AppStoredRecipesResponse("1", [new AppStoredRecipe(Soup, null)]),
                "/shopping-list" => new AppShoppingListResponse("1", null, []),
                "/week-plan" => new AppWeekPlanResponse(Today, Today.AddDays(13), []),
                "/diary" => new AppDiaryResponse([new("p1", "Alex"), new("p2", "Robin")], []),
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
}
