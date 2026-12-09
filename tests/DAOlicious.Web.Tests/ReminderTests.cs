using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Reminders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The daily reminder's store, timing and wake-up (docs/plans/reminders.md, ADR 0049).</summary>
public sealed class ReminderTests : IDisposable
{
    private const string Key = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string Auth = "BTBZMqHH6r4Tts7J_aSIgg";
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 16, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-reminders-" + Guid.NewGuid().ToString("N"));

    public ReminderTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private static PushEndpoint Device(string id = "a") => new($"https://web.push.apple.com/{id}", Key, Auth);

    [Fact]
    public void ADeviceThatSubscribesAgain_KeepsOneEntry()
    {
        var store = new ReminderStore(new HouseholdFolder(_dir));
        var first = store.Save("acc", Device(), 17, [ReminderKind.Fresh], "de", Now);
        store.MarkSent(first.Id, new DateOnly(2026, 12, 9));

        var again = store.Save("acc", Device(), 20, [ReminderKind.Fresh, ReminderKind.Thaw, ReminderKind.Thaw], "en", Now.AddDays(1));

        var only = Assert.Single(store.All());
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(20, only.Hour);
        Assert.Equal([ReminderKind.Fresh, ReminderKind.Thaw], only.Kinds);
        Assert.Equal("en", only.Language);
        Assert.Equal(new DateOnly(2026, 12, 9), only.LastSentDay);
        Assert.Equal(Now, only.CreatedAt);
    }

    [Fact]
    public void AnHourOutsideTheChoices_FallsBackToTheDefault()
    {
        var store = new ReminderStore(new HouseholdFolder(_dir));

        Assert.Equal(ReminderHours.Default, store.Save("acc", Device(), 3, [], "de", Now).Hour);
    }

    [Fact]
    public void OnlyTheOwnAccount_CanFindOrRemoveASubscription()
    {
        var store = new ReminderStore(new HouseholdFolder(_dir));
        var mine = store.Save("acc", Device(), 17, [ReminderKind.Thaw], "de", Now);

        Assert.Null(store.Find(mine.Id, "other"));
        Assert.False(store.Remove(mine.Id, "other"));
        Assert.NotNull(store.Find(mine.Id, "acc"));
        Assert.True(store.Remove(mine.Id, "acc"));
        Assert.Empty(store.All());
    }

    [Theory]
    [InlineData(16, null, false)]
    [InlineData(17, null, true)]
    [InlineData(19, null, true)]
    [InlineData(20, null, false)]
    [InlineData(18, "2026-12-09", false)]
    [InlineData(18, "2026-12-08", true)]
    public void DueFromTheChosenHour_ForThreeHours_OncePerDay(int hour, string? lastSent, bool due)
    {
        var subscription = new ReminderSubscription(
            "s", "acc", Device().Url, Key, Auth, 17, [ReminderKind.Fresh], "de", Now,
            lastSent is null ? null : DateOnly.Parse(lastSent, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(due, ReminderDue.IsDue(subscription, new DateTime(2026, 12, 9, hour, 10, 0)));
    }

    [Fact]
    public void FormKinds_KeepKnownOnes()
    {
        Assert.Equal([ReminderKind.Thaw, ReminderKind.Fresh], ReminderEndpoints.Kinds(["Thaw", "fresh", "Opened", null, "1", "Thaw"]));
    }

    [Fact]
    public async Task WakeUp_NeedsTheMachinePassword_AndTheKey()
    {
        _ = Directory.CreateDirectory(Path.Combine(_dir, "a"));
        await using var without = new Factory(Path.Combine(_dir, "a"), vapid: null);
        using var client = Machine(without.CreateClient());
        using var notSetUp = await client.PostAsync(new Uri(ReminderEndpoints.RunPath, UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, notSetUp.StatusCode);

        _ = Directory.CreateDirectory(Path.Combine(_dir, "b"));
        await using var with = new Factory(Path.Combine(_dir, "b"), NewKey());
        using var anonymous = with.CreateClient();
        using var denied = await anonymous.PostAsync(new Uri(ReminderEndpoints.RunPath, UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Fact]
    public async Task WakeUp_ForgetsDevicesOfAccountsThatAreGone_AndReportsTheRun()
    {
        var dir = Path.Combine(_dir, "c");
        _ = Directory.CreateDirectory(dir);
        await using var factory = new Factory(dir, NewKey());
        using var client = Machine(factory.CreateClient());
        var store = factory.Services.GetRequiredService<HouseholdRegistry>().Home.Reminders;
        // 16:00 UTC is 17:00 in Zurich: due.
        _ = store.Save("gone-account", Device(), 17, [ReminderKind.Fresh], "de", Now);

        using var response = await client.PostAsync(new Uri(ReminderEndpoints.RunPath, UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, result.RootElement.GetProperty("due").GetInt32());
        Assert.Equal(1, result.RootElement.GetProperty("gone").GetInt32());
        Assert.Empty(store.All());
        using var status = JsonDocument.Parse(await client.GetStringAsync(new Uri("/ops/status", UriKind.Relative)));
        var reminders = status.RootElement.GetProperty("reminders");
        Assert.True(reminders.GetProperty("configured").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, reminders.GetProperty("lastRunAt").ValueKind);
    }

    private static HttpClient Machine(HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("dao:geheim")));
        return client;
    }

    private static string NewKey()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return Convert.ToBase64String(ec.ExportPkcs8PrivateKey());
    }

    private sealed class Factory(string dir, string? vapid) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("Daolicious:TimeZone", "Europe/Zurich")
                .UseSetting(PushKeys.ConfigKey, vapid ?? "");
            _ = builder.ConfigureServices(s => s.AddSingleton<TimeProvider>(new FixedTime()));
        }
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
