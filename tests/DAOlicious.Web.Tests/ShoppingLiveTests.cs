using DAOlicious.Data;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Live shopping list: version signal of the store and the Server-Sent Events stream.</summary>
public sealed class ShoppingLiveTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-shop-live-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _list;

    public ShoppingLiveTests()
    {
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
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
        var waiting = _list.WaitForChangeAsync(CancellationToken.None);

        _list.RemoveRecipe("not-on-the-list");
        _list.RemoveDone();
        _list.Toggle(null);
        _list.SetDone([(ShoppingList.KeyOf("Brot"), false)]); // offline sync replaying the current state

        Assert.Equal(before, _list.Version);
        Assert.False(waiting.IsCompleted);
        _ = Assert.Single(_list.GetAll());
    }

    [Fact]
    public async Task WaitForChange_CompletesOnWrite_AndHonoursCancel()
    {
        var waiting = _list.WaitForChangeAsync(CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        _ = _list.AddOwn("Milch");
        await waiting.WaitAsync(Patience);

        using var cancel = new CancellationTokenSource();
        var next = _list.WaitForChangeAsync(cancel.Token);
        await cancel.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next);
    }

    [Fact]
    public async Task Stream_SendsCurrentVersion_ThenEachChange()
    {
        using var cancel = new CancellationTokenSource(Patience);
        await using var stream = ShoppingLiveEndpoints.Versions(_list, TimeProvider.System, cancel.Token)
            .GetAsyncEnumerator(cancel.Token);

        Assert.True(await stream.MoveNextAsync());
        Assert.Equal(_list.Version, stream.Current.Data);

        var next = stream.MoveNextAsync().AsTask();
        _ = _list.AddOwn("Eier");
        Assert.True(await next);
        Assert.Equal(_list.Version, stream.Current.Data);
        Assert.Equal("message", stream.Current.EventType);
    }

    [Fact]
    public async Task Stream_DoesNotMissAChangeMadeRightAfterAnEvent()
    {
        using var cancel = new CancellationTokenSource(Patience);
        await using var stream = ShoppingLiveEndpoints.Versions(_list, TimeProvider.System, cancel.Token)
            .GetAsyncEnumerator(cancel.Token);
        Assert.True(await stream.MoveNextAsync());

        // Written while the first event is still on its way, before the stream waits again.
        _ = _list.AddOwn("Butter");

        Assert.True(await stream.MoveNextAsync()); // well before the 25 s ping
        Assert.Equal(_list.Version, stream.Current.Data);
        Assert.Equal("message", stream.Current.EventType);
    }

    [Fact]
    public async Task Stream_EndsWhenCancelled()
    {
        using var cancel = new CancellationTokenSource();
        await using var stream = ShoppingLiveEndpoints.Versions(_list, TimeProvider.System, cancel.Token)
            .GetAsyncEnumerator(CancellationToken.None);
        Assert.True(await stream.MoveNextAsync());

        var next = stream.MoveNextAsync().AsTask();
        await cancel.CancelAsync();

        Assert.False(await next.WaitAsync(Patience));
    }

    [Fact]
    public async Task Endpoint_StreamsEventsBehindThePage()
    {
        await using var factory = new LiveFactory(_list);
        using var client = factory.CreateClient();
        using var cancel = new CancellationTokenSource(Patience);

        using var response = await client.GetAsync(
            new Uri(ShoppingLiveEndpoints.LivePath, UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancel.Token));

        Assert.Equal($"data: {_list.Version}", await NextDataLine(reader, cancel.Token));
        _ = _list.AddOwn("Reis");
        Assert.Equal($"data: {_list.Version}", await NextDataLine(reader, cancel.Token));
    }

    [Fact]
    public async Task Page_CarriesTheLiveVersion()
    {
        await using var factory = new LiveFactory(_list);
        using var client = factory.CreateClient();
        _ = _list.AddOwn("Brot");

        var html = await client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative));

        Assert.Contains($"data-live=\"{ShoppingLiveEndpoints.LivePath}\"", html, StringComparison.Ordinal);
        Assert.Contains($"data-live-version=\"{_list.Version}\"", html, StringComparison.Ordinal);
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

    private sealed class LiveFactory(ShoppingListStore list) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<ShoppingShareStore>();
                _ = services.AddSingleton(list);
                _ = services.AddSingleton(new ShoppingShareStore(
                    Path.Combine(Path.GetDirectoryName(list.FilePath)!, "shopping-share.json"), TimeProvider.System));
            });
        }
    }
}
