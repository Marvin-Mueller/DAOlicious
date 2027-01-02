using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Reminders;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>One wake-up over several households: each device hears about its own household only.</summary>
public sealed class ReminderRunTests : IDisposable
{
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly DateOnly Today = new(2026, 12, 9);

    private readonly TestDataDir _dir = new("dao-reminder-run-");

    public ReminderRunTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Theory]
    [InlineData(7, 0, true, "Mitnehmen: Scheine, Kühltasche")]
    [InlineData(7, 0, false, "Mitnehmen: Scheine, Kühltasche")]
    [InlineData(17, 1, true, "Morgen mitnehmen: Scheine, Kühltasche")]
    [InlineData(17, 1, false, "Morgen mitnehmen: Scheine, Kühltasche")]
    [InlineData(7, 1, true, null)] // the evening says it
    [InlineData(17, 0, true, null)] // too late for today
    public async Task OnlyTheHouseholdWithASlip_IsToldWhatIsStillToPack(int hour, int tripInDays, bool first, string? expected)
    {
        var (sent, quiet) = await RunAsync(hour, tripInDays, first);
        Assert.Equal(expected is null ? [] : [(first ? "/one" : "/two", expected)], sent);
        Assert.Equal(expected is null ? 2 : 1, quiet);
    }

    [Fact]
    public async Task AHouseholdThatSwitchedShoppingOff_HearsNothing_LikeItsStartPage()
    {
        var (sent, _) = await RunAsync(7, 0, first: true, (home, _) => home.Areas.Save(FeatureAreaChoice.With([FeatureArea.WeekPlan])));
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData(21, null)] // at ten the morning before
    [InlineData(45, "Mitnehmen: Scheine, Ausweis, Kühltasche")] // two days ago was for another trip
    public async Task WhatWasPackedOnTheDayBefore_Counts_WheneverThatDay(int hoursAgo, string? expected)
    {
        var (sent, _) = await RunAsync(7, 0, first: true, (home, now) =>
        {
            foreach (var item in TakeAlong.All)
            {
                home.BorderTrip.Pack(item, true, null, now.AddHours(-hoursAgo));
            }
        });
        Assert.Equal(expected is null ? [] : [("/one", expected)], sent);
    }

    private async Task<(IReadOnlyList<(string Device, string Body)> Sent, int Quiet)> RunAsync(
        int hour, int tripInDays, bool first, Action<HouseholdStores, DateTimeOffset>? then = null)
    {
        using var push = new PushService();
        await using var factory = new Factory(_dir, hour, push);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("dao:geheim")));
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        var second = registry.Find(registry.Index!.Create("Zweite").Id)!;
        var accounts = factory.Services.GetRequiredService<AccountStore>();
        foreach (var (home, device) in new[] { (registry.Home, "one"), (second, "two") })
        {
            Assert.True(accounts.TryCreate(new Account
            {
                Id = device,
                Name = device,
                SecurityStamp = "s",
                CreatedAt = factory.Now,
                HouseholdId = home.Id,
                ProfileId = home.People.GetAll()[0].Id,
            }));
            _ = home.Reminders.Save(device, new PushEndpoint($"https://web.push.apple.com/{device}", PushDevice.Public, PushDevice.Auth), hour, [ReminderKind.TakeAlong], "de", factory.Now);
        }

        PlanTrip(first ? registry.Home : second, Today.AddDays(tripInDays), factory.Now);
        then?.Invoke(first ? registry.Home : second, factory.Now);

        using var run = await client.PostAsync(new Uri(ReminderEndpoints.RunPath, UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.OK, run.StatusCode);
        using var result = JsonDocument.Parse(await run.Content.ReadAsStringAsync());
        return ([.. push.Sent], result.RootElement.GetProperty("quiet").GetInt32());
    }

    /// <summary>A stamped slip, its shop's usual day, something cold on the list, and the ID already packed.</summary>
    private static void PlanTrip(HouseholdStores home, DateOnly day, DateTimeOffset now)
    {
        var slip = home.ExportSlips.Add(ExportSlip.Of(German, Today.AddDays(-9), 80m, "CH")!);
        home.ExportSlips.Stamp(slip.Id, stamped: true, now);
        home.WalkOrders.Record(
            from weeks in Enumerable.Range(1, ShoppingDay.MinWeeks)
            from line in Enumerable.Range(0, ShoppingDay.MinLines)
            select new WalkTick(German.Id, $"item{line}", "other", new DateTimeOffset(day.AddDays(-7 * weeks), new TimeOnly(12, line), TimeSpan.Zero)));
        _ = home.ShoppingList.AddOwn("Hackfleisch", department: "meat-fish");
        home.BorderTrip.Pack(TakeAlong.Id, true, null, now);
    }

    private sealed class Factory(string dir, int hour, PushService push) : WebApplicationFactory<Program>
    {
        /// <summary>That hour in Zurich in winter.</summary>
        public DateTimeOffset Now { get; } = new(Today, new TimeOnly(hour - 1, 10), TimeSpan.Zero);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            _ = builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .UseSetting("Daolicious:TimeZone", "Europe/Zurich")
                .UseSetting(PushKeys.ConfigKey, Convert.ToBase64String(ec.ExportPkcs8PrivateKey()));
            _ = builder.ConfigureServices(s =>
            {
                _ = s.AddSingleton<TimeProvider>(new FixedTime(Now));
                _ = s.AddHttpClient(WebPushSender.ClientName).ConfigurePrimaryHttpMessageHandler(() => push);
            });
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>Takes every push and reads it as the device would.</summary>
    private sealed class PushService : HttpMessageHandler
    {
        public List<(string Device, string Body)> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var key = PushDevice.Key(PushDevice.Private, PushDevice.Public);
            using var message = JsonDocument.Parse(PushDevice.Decrypt(await request.Content!.ReadAsByteArrayAsync(cancellationToken), key, PushDevice.B(PushDevice.Auth)));
            Sent.Add((request.RequestUri!.AbsolutePath, message.RootElement.GetProperty("body").GetString()!));
            return new HttpResponseMessage(HttpStatusCode.Created);
        }
    }
}
