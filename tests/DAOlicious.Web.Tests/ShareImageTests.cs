using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The share key and <c>POST /share/image</c> of the iPhone image Shortcut (ADR 0081).</summary>
public sealed class ShareImageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-share-image-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();

    public ShareImageTests()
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
        Assert.Null(store.CreateShareKey("unknown"));

        var first = store.CreateShareKey("a1")!;
        var second = store.CreateShareKey("a1")!;

        Assert.StartsWith(AccountStore.ShareKeyPrefix, second, StringComparison.Ordinal);
        Assert.Null(store.FindByShareKey(first));
        Assert.Equal("a1", new AccountStore(FilePath, _time).FindByShareKey(second)?.Id);
        Assert.DoesNotContain(second, System.IO.File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.Equal(_time.GetUtcNow(), store.Find("a1")!.ShareKey!.CreatedAt);

        store.RevokeShareKey("a1");
        Assert.Null(store.FindByShareKey(second));
        Assert.Null(store.Find("a1")!.ShareKey);
    }

    [Fact]
    public void ANewSecurityStampEndsTheKey()
    {
        var store = StoreWithAccount();
        var key = store.CreateShareKey("a1")!;
        var account = store.Find("a1")!;
        account.SecurityStamp = "after-passkey-removed";
        Assert.True(store.TryUpdate(account));

        Assert.Null(store.FindByShareKey(key));
        // The key card then offers "Create" instead of showing the dead key as active.
        Assert.NotNull(store.Find("a1")!.ShareKey);
        Assert.Null(store.Find("a1")!.LiveShareKey);
    }

    [Fact]
    public void OtherTokensAreNoShareKey()
    {
        var store = StoreWithAccount();
        var token = store.CreateApiToken("a1");
        var agent = store.CreateAgentKey("a1");
        _ = store.CreateShareKey("a1");

        Assert.Null(store.FindByShareKey(token));
        Assert.Null(store.FindByShareKey(agent));
        Assert.Null(store.FindByShareKey(null));
        Assert.Null(store.FindByShareKey(AccountStore.ShareKeyPrefix + new string('x', 200)));
    }

    [Fact]
    public void TheDailyCapCountsPerAccountAndStartsAgainTheNextDay()
    {
        var quota = new ShareImageQuota(_time);
        for (var i = 0; i < ShareImageQuota.PerDay; i++)
        {
            Assert.True(quota.TryTake("a1"));
        }

        Assert.False(quota.TryTake("a1"));
        Assert.True(quota.TryTake("a2"));

        _time.Advance(TimeSpan.FromDays(1));
        Assert.True(quota.TryTake("a1"));
    }

    [Fact]
    public async Task AnImageWithTheKeyBecomesADraftOfTheOwnersHousehold()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true);
        using var client = Client(factory);

        using var answer = await PostAsync(client, key, Image("bildschirmfoto.png", "image/png"), Image("seite2.jpg", "image/jpeg"));
        var text = await answer.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Accepted, answer.StatusCode);
        Assert.StartsWith("text/plain", answer.Content.Headers.ContentType?.ToString(), StringComparison.Ordinal);
        Assert.Contains("/import/status/", text, StringComparison.Ordinal);
        var drafts = factory.Services.GetRequiredService<HouseholdRegistry>().Home.Drafts.Root;
        var input = Assert.Single(Directory.GetDirectories(drafts));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(input, "input")).Length);
        _ = Assert.Single(factory.Services.GetRequiredService<IImportJobScheduler>().Recent(10), j => j.Kind == ImportJobKind.ExtractDraft);
    }

    [Fact]
    public async Task TheAnswerIsInThePhonesLanguage()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true);
        using var client = Client(factory);
        client.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue("en"));

        using var answer = await PostAsync(client, "daoshare_wrong", Image("a.png", "image/png"));
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.Contains("Create a new one", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.NotNull(key);
    }

    [Fact]
    public async Task WrongInputsGetPlainSentences()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true);
        using var client = Client(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, null, Image("a.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await PostAsync(client, key, Image("rezept.pdf", "application/pdf"))).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await PostAsync(client, key, Image("notiz.txt", "text/plain"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, key)).StatusCode);
        var tooMany = Enumerable.Range(0, DraftEndpoints.MaxFiles + 1).Select(i => Image($"{i}.png", "image/png")).ToArray();
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await PostAsync(client, key, tooMany)).StatusCode);
        Assert.Empty(DraftFolders(factory));
    }

    [Fact]
    public async Task WithoutClaudeTheEndpointSaysReadingIsOff()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: false);
        using var client = Client(factory);

        using var answer = await PostAsync(client, key, Image("a.png", "image/png"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(await answer.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task TheKeyOpensNothingElse()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true);
        using var client = Client(factory);

        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, "/"), (HttpMethod.Get, "/profile"), (HttpMethod.Get, "/import"), (HttpMethod.Post, "/import/extract"),
            (HttpMethod.Post, "/share"), (HttpMethod.Get, "/data/export"), (HttpMethod.Get, ShareImageEndpoint.Path),
        })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Add(ShareImageEndpoint.Header, key);
            using var response = await client.SendAsync(request);
            Assert.True(
                response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Redirect or HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound,
                $"{method} {path}: {response.StatusCode}");
            Assert.True(
                response.StatusCode != HttpStatusCode.Redirect
                    || response.Headers.Location?.OriginalString.StartsWith(AccountEndpoints.SignInPath, StringComparison.Ordinal) == true,
                $"{method} {path} went to {response.Headers.Location}");
        }

        Assert.Empty(DraftFolders(factory));
    }

    [Fact]
    public async Task WrongKeysCountAsGuesses()
    {
        _ = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true);
        using var client = Client(factory);

        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, "daoshare_falsch", Image("a.png", "image/png"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostAsync(client, "daoshare_falsch", Image("a.png", "image/png"))).StatusCode);
    }

    private static string[] DraftFolders(HostedFactory factory) =>
        Directory.Exists(factory.Services.GetRequiredService<HouseholdRegistry>().Home.Drafts.Root)
            ? Directory.GetDirectories(factory.Services.GetRequiredService<HouseholdRegistry>().Home.Drafts.Root)
            : [];

    private static HttpClient Client(HostedFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static (string Name, string Type) Image(string name, string type) => (name, type);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? key, params (string Name, string Type)[] images)
    {
        using var note = new StringContent("nothing");
        using var form = new MultipartFormDataContent();
        var files = images.Select(static i => (i.Name, Content: File(i.Type))).ToList();
        foreach (var (name, content) in files)
        {
            form.Add(content, ShareImageEndpoint.Field, name);
        }

        if (images.Length == 0)
        {
            form.Add(note, "note");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, ShareImageEndpoint.Path) { Content = form };
        if (key is not null)
        {
            request.Headers.Add(ShareImageEndpoint.Header, key);
        }

        return await client.SendAsync(request);
    }

    private static ByteArrayContent File(string type)
    {
        var content = new ByteArrayContent([1, 2, 3]);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return content;
    }

    [Fact]
    public async Task ABodyOverTheFormLimitGetsThePlainTooLargeSentence()
    {
        var key = StoreWithAccount().CreateShareKey("a1");
        await using var factory = new HostedFactory(_dir, reading: true, multipartLimit: 1024);
        using var client = Client(factory);

        using var big = new ByteArrayContent(new byte[4096]);
        big.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { big, ShareImageEndpoint.Field, "gross.png" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, ShareImageEndpoint.Path) { Content = form };
        request.Headers.Add(ShareImageEndpoint.Header, key);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.DoesNotContain("<html", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(DraftFolders(factory));
    }

    private sealed class HostedFactory(string dir, bool reading, long? multipartLimit = null) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", "geheim")
                .ConfigureServices(services =>
                {
                    // Nothing is read here: the job stays queued in a scheduler without a worker.
                    _ = services.AddSingleton(new DraftReading(reading));
                    _ = services.AddSingleton<IImportJobScheduler>(new ImportJobScheduler(TimeProvider.System));
                    if (multipartLimit is { } limit)
                    {
                        _ = services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = limit);
                    }
                });
    }
}
