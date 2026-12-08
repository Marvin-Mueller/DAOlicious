using System.Net;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The agent key for automated checks from the cloud (ADR 0038).</summary>
public sealed class AgentAccessTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-agent-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();

    public AgentAccessTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    private string FilePath => Path.Combine(_dir, AccountStore.FileName);

    /// <inheritdoc/>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private AccountStore StoreWithAccount()
    {
        var store = new AccountStore(FilePath, _time);
        Assert.True(store.TryCreate(new Account { Id = "a1", Name = "Alex", SecurityStamp = "s", CreatedAt = DateTimeOffset.UnixEpoch }));
        return store;
    }

    [Fact]
    public void OnlyTheLatestKeyCountsAndOnlyItsHashIsStored()
    {
        var store = StoreWithAccount();
        Assert.Null(store.CreateAgentKey("unknown"));

        var first = store.CreateAgentKey("a1")!;
        var second = store.CreateAgentKey("a1")!;

        Assert.StartsWith(AccountStore.AgentKeyPrefix, second, StringComparison.Ordinal);
        Assert.False(store.IsAgentKey(first));
        Assert.True(new AccountStore(FilePath, _time).IsAgentKey(second));
        Assert.DoesNotContain(second, File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal("a1", store.CurrentAgentKey!.CreatedBy);

        store.RevokeAgentKey();
        Assert.False(store.IsAgentKey(second));
        Assert.Null(store.CurrentAgentKey);
    }

    [Fact]
    public void AnExtensionTokenIsNoAgentKey()
    {
        var store = StoreWithAccount();
        var token = store.CreateApiToken("a1");
        _ = store.CreateAgentKey("a1");

        Assert.False(store.IsAgentKey(token));
        Assert.False(store.IsAgentKey(null));
        Assert.False(store.IsAgentKey(AccountStore.AgentKeyPrefix + new string('x', 200)));
    }

    [Fact]
    public async Task TheKeyOpensOnlyTheOpsStatusReadOnly()
    {
        var key = StoreWithAccount().CreateAgentKey("a1")!;
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ops/status", key)).StatusCode);

        // Personal data, backups and every change stay closed (Marvin, 2026-12-08: demo household first).
        foreach (var path in new[] { "/", "/tagebuch", "/profile", "/einkauf", "/ops/backup", "/ops/feedback" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, path, key)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, "/ops/feedback/erledigt", key)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, "/ops/status", key)).StatusCode);
    }

    [Fact]
    public async Task WithTheDemoHouseholdTheAgentSeesOnlyMadeUpPeople()
    {
        var key = StoreWithAccount().CreateAgentKey("a1")!;
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        _ = registry.Home.Get<ProfileStore>().Save(null, "Robin", DAOlicious.Domain.IntoleranceSettings.Default);
        var demoDir = Path.Combine(_dir, "households", HouseholdRegistry.DemoId);
        registry.UseDemo(new HouseholdSetup(
            HouseholdRegistry.DemoId, new HouseholdFolder(demoDir), Path.Combine(demoDir, "profiles.json"),
            Path.Combine(demoDir, "recipes.db"), Path.Combine(demoDir, "recipe-photos")));
        AgentDemoHousehold.Fill(registry.Demo!);

        foreach (var path in new[] { "/", "/profile", "/woche", "/einkauf", "/tagebuch" })
        {
            using var page = await SendAsync(client, HttpMethod.Get, path, key);
            var html = await page.Content.ReadAsStringAsync();
            Assert.True(page.StatusCode == HttpStatusCode.OK, $"{path}: {page.StatusCode}");
            Assert.DoesNotContain("Robin", html, StringComparison.Ordinal);
        }

        var settings = await (await SendAsync(client, HttpMethod.Get, "/profile", key)).Content.ReadAsStringAsync();
        Assert.Contains("Sam", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"zugang\"", settings, StringComparison.Ordinal);

        // Accounts, imports, exports, feedback, backups and outbound links stay closed.
        foreach (var (method, path) in new[]
        {
            (HttpMethod.Post, "/konto/agent"), (HttpMethod.Get, "/import"), (HttpMethod.Get, "/daten/export"),
            (HttpMethod.Post, "/daten/import"), (HttpMethod.Post, "/feedback"), (HttpMethod.Get, "/ops/backup"),
            (HttpMethod.Post, "/einkauf/bring"), (HttpMethod.Post, "/einkauf/maerkte"), (HttpMethod.Get, "/recipe-images/x.jpg"),
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, method, path, key)).StatusCode);
        }

        // Without the key, a person still works on home.
        Assert.DoesNotContain(registry.Home.Get<ProfileStore>().GetAll(), p => p.Name == "Sam");
    }

    [Fact]
    public async Task AWrongKeyIsRefusedAndCountsAsAGuess()
    {
        _ = StoreWithAccount().CreateAgentKey("a1");
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, "/ops/status", "daoagent_falsch")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(client, HttpMethod.Get, "/ops/status", "daoagent_falsch")).StatusCode);
    }

    [Fact]
    public async Task WithoutAKeyTheOpsStatusStaysClosed()
    {
        _ = StoreWithAccount();
        await using var factory = new HostedFactory(_dir);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(new Uri("/ops/status", UriKind.Relative))).StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string key)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Accept.ParseAdd("text/html");
        request.Headers.Add(AgentAccessMiddleware.Header, key);
        return await client.SendAsync(request);
    }

    private sealed class HostedFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim");
    }
}
