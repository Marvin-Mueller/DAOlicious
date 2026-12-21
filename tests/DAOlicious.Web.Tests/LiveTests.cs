using System.Net.ServerSentEvents;
using System.Reflection;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Live pages (ADR 0089): the household's data stamp, on every page and in the Server-Sent Events stream.</summary>
public sealed class LiveTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-live-" + Guid.NewGuid().ToString("N"));
    private readonly HouseholdFolder _home;

    private string RecipeDb => Path.Combine(_dir, "recipes.db");

    private readonly ShoppingListStore _list;

    public LiveTests()
    {
        _ = Directory.CreateDirectory(_dir);
        // As in production the DB is there: opening a missing one creates it, which is a change.
        File.WriteAllBytes(RecipeDb, []);
        _home = new HouseholdFolder(_dir);
        _list = new ShoppingListStore(_home.PathOf(ShoppingListStore.FileName), _home.Gate, _home.Stamp);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Version_ChangesWithEveryWrite_NotWithReads()
    {
        var before = _list.Version;
        _ = _list.GetAll();
        Assert.Equal(before, _list.Version);

        _ = _list.AddOwn("Brot");
        var afterAdd = _list.Version;
        Assert.NotEqual(before, afterAdd);

        _list.Toggle(ShoppingList.KeyOf("Brot"));
        Assert.NotEqual(afterAdd, _list.Version);
    }

    [Fact]
    public void Version_StaysWhenAWriteChangesNothing()
    {
        _ = _list.AddOwn("Brot");
        var before = _list.Version;
        var waiting = _home.Stamp.WaitForChangeAsync(CancellationToken.None);

        _list.RemoveRecipe("not-on-the-list");
        _list.RemoveDone();
        _list.Toggle(null);
        _list.SetDone([(ShoppingList.KeyOf("Brot"), false)]); // offline sync replaying the current state

        Assert.Equal(before, _list.Version);
        Assert.False(waiting.IsCompleted);
        _ = Assert.Single(_list.GetAll());
    }

    [Fact]
    public async Task Stamp_WakesWaitersOnAWrite_AndHonoursCancel()
    {
        var waiting = _home.Stamp.WaitForChangeAsync(CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        _ = _list.AddOwn("Milch");
        await waiting.WaitAsync(Patience);

        using var cancel = new CancellationTokenSource();
        var next = _home.Stamp.WaitForChangeAsync(cancel.Token);
        await cancel.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next);
    }

    [Fact]
    public void Stamp_StaysWhenASaveKeepsTheContent()
    {
        var file = _home.ListFile<string>("notes.json");
        file.Save(["a"]);
        var before = _home.Stamp.Version;

        file.Save(["a"]);
        Assert.Equal(before, _home.Stamp.Version);

        file.Save(["b"]);
        Assert.NotEqual(before, _home.Stamp.Version);
    }

    [Fact]
    public async Task OwnChanges_AreToldFromSomeoneElses()
    {
        var allOwn = _home.Stamp.CountOwn();
        Assert.True(allOwn());

        // The request's own writes, also from a store it awaits.
        _ = _list.AddOwn("Eier");
        _ = await Task.Run(() => _list.AddOwn("Butter"));
        Assert.True(allOwn());

        // Another request has its own execution context.
        Task other;
        using (ExecutionContext.SuppressFlow())
        {
            other = Task.Run(() => _list.AddOwn("Brot"));
        }

        await other;
        Assert.False(allOwn());
    }

    /// <summary>
    /// The stores keep an optional stamp for unit tests, so this pins the app's wiring: a store
    /// file without the household's stamp would leave other people's pages old.
    /// </summary>
    [Fact]
    public void EveryStoreFile_CarriesTheHouseholdsStamp()
    {
        var stores = new HouseholdStores("one", _home, TimeProvider.System);
        var files = typeof(HouseholdStores).GetProperties()
            .Select(p => p.GetValue(stores))
            .OfType<object>()
            .SelectMany(store => Fields(store).Select(f => (Name: $"{store.GetType().Name}.{f.Name}", Value: f.GetValue(store))))
            .Where(f => f.Value?.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(JsonListFile<>))
            .ToList();

        Assert.True(files.Count >= 25, $"only {files.Count} store files found");
        Assert.All(files, f => Assert.True(
            Fields(f.Value!).Any(x => ReferenceEquals(x.GetValue(f.Value), _home.Stamp)), $"{f.Name} has no stamp"));
    }

    [Fact]
    public void SharedTrip_BumpsTheStamp()
    {
        _list.ChooseTrip("node/1");
        var before = _home.Stamp.Version;
        Assert.True(_list.StartTogether([new ShoppingPart("a", ["produce"]), new ShoppingPart("b", ["bakery"])], DateTimeOffset.UnixEpoch));
        Assert.NotEqual(before, _home.Stamp.Version);
    }

    [Fact]
    public async Task Stream_SendsCurrentStamp_ThenEachChange()
    {
        using var cancel = new CancellationTokenSource(Patience);
        await using var stream = Stream(cancel.Token).GetAsyncEnumerator(cancel.Token);

        Assert.True(await stream.MoveNextAsync());
        Assert.Equal(_home.Stamp.Version, stream.Current.Data);

        var next = stream.MoveNextAsync().AsTask();
        _ = _list.AddOwn("Eier");
        Assert.True(await next);
        Assert.Equal(_home.Stamp.Version, stream.Current.Data);
        Assert.Equal("message", stream.Current.EventType);
    }

    [Fact]
    public async Task Stream_DoesNotMissAChangeMadeRightAfterAnEvent()
    {
        using var cancel = new CancellationTokenSource(Patience);
        await using var stream = Stream(cancel.Token).GetAsyncEnumerator(cancel.Token);
        Assert.True(await stream.MoveNextAsync());

        // Written while the first event is still on its way, before the stream waits again.
        _ = _list.AddOwn("Butter");

        Assert.True(await stream.MoveNextAsync()); // well before the 25 s ping
        Assert.Equal(_home.Stamp.Version, stream.Current.Data);
        Assert.Equal("message", stream.Current.EventType);
    }

    [Fact]
    public async Task Stream_EndsWhenCancelled()
    {
        using var cancel = new CancellationTokenSource();
        await using var stream = Stream(cancel.Token).GetAsyncEnumerator(CancellationToken.None);
        Assert.True(await stream.MoveNextAsync());

        var next = stream.MoveNextAsync().AsTask();
        await cancel.CancelAsync();

        Assert.False(await next.WaitAsync(Patience));
    }

    [Theory]
    [InlineData("/week")]
    [InlineData("/shopping")]
    [InlineData("/diary")]
    [InlineData("/profile")]
    public async Task Page_CarriesTheStampOfTheStream(string path)
    {
        await using var factory = new LiveFactory(_dir);
        using var client = factory.CreateClient();
        using var cancel = new CancellationTokenSource(Patience);

        using var page = await client.GetAsync(new Uri(path, UriKind.Relative), cancel.Token);
        var stamp = Assert.Single(page.Headers.GetValues(DataStamp.Header));
        var html = await page.Content.ReadAsStringAsync(cancel.Token);
        Assert.Contains($"data-live=\"{LiveEndpoints.LivePath}\" data-live-version=\"{stamp}\"", html, StringComparison.Ordinal);

        using var response = await client.GetAsync(
            new Uri(LiveEndpoints.LivePath, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancel.Token));
        Assert.Equal($"data: {stamp}", await NextDataLine(reader, cancel.Token));

        // Any store of the household, not just the shopping list.
        _ = factory.Services.GetRequiredService<GroupStore>().Save(null, "Sonntag", [ProfileStore.DefaultId], isDefault: false);
        var next = await NextDataLine(reader, cancel.Token);
        Assert.NotEqual($"data: {stamp}", next);
        Assert.Equal(next, $"data: {await StampOf(client, path)}");
    }

    [Fact]
    public async Task Stamp_FollowsThePartyAndTheRecipes()
    {
        await using var factory = new LiveFactory(_dir);
        using var client = factory.CreateClient();
        var before = await StampOf(client, "/week");
        Assert.Equal(before, await StampOf(client, "/week"));
        Assert.NotEqual(before, await StampOf(client, "/week", $"{AudienceResolver.GuestCookieName}=2"));

        File.SetLastWriteTimeUtc(RecipeDb, DateTime.UtcNow.AddMinutes(1));
        Assert.NotEqual(before, await StampOf(client, "/week"));
    }

    [Fact]
    public async Task PagesWithoutSignIn_CarryNoStamp()
    {
        await using var factory = new LiveFactory(_dir);
        using var client = factory.CreateClient();

        using var page = await client.GetAsync(new Uri("/privacy", UriKind.Relative));

        Assert.False(page.Headers.Contains(DataStamp.Header));
        Assert.DoesNotContain("data-live=", await page.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private IAsyncEnumerable<SseItem<string>> Stream(CancellationToken cancel) =>
        LiveEndpoints.Stamps(() => _home.Stamp.Version, _home.Stamp, TimeProvider.System, cancel);

    private static FieldInfo[] Fields(object of) =>
        of.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    private static async Task<string> StampOf(HttpClient client, string path, string? cookie = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        using var page = await client.SendAsync(request);
        return Assert.Single(page.Headers.GetValues(DataStamp.Header));
    }

    private static async Task<string?> NextDataLine(StreamReader reader, CancellationToken cancel)
    {
        while (await reader.ReadLineAsync(cancel) is { } line)
        {
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                return line;
            }
        }

        return null;
    }

    /// <summary>UseSetting: Program.cs reads the paths before Build().</summary>
    private sealed class LiveFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"));
    }
}
