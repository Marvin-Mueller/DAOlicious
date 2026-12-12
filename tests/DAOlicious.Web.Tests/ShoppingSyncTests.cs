using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Explicit tick-off states, as a phone sends them after shopping offline (ADR 0017).</summary>
public sealed class ShoppingSyncStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-shop-sync-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _store;

    public ShoppingSyncStoreTests()
    {
        _store = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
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
    public void SetDone_IsSafeToReplay()
    {
        _ = _store.AddOwn("Brot");
        _ = _store.AddOwn("Milch");
        (string, bool)[] changes = [(ShoppingList.KeyOf("Brot"), true)];

        _store.SetDone(changes);
        _store.SetDone(changes);

        Assert.Equal([true, false], _store.GetAll().Select(e => e.Done));
    }

    [Fact]
    public void SetDone_OpensAgain_AndSkipsRemovedLines()
    {
        _ = _store.AddOwn("Brot");
        _store.Toggle(ShoppingList.KeyOf("Brot"));

        _store.SetDone([(ShoppingList.KeyOf("Brot"), false), (ShoppingList.KeyOf("Weg"), true), ("", true)]);

        var entry = Assert.Single(_store.GetAll());
        Assert.False(entry.Done);
    }

    [Fact]
    public void SetDone_LastChangePerLineWins()
    {
        _ = _store.AddOwn("Brot");

        _store.SetDone([(ShoppingList.KeyOf("Brot"), true), (ShoppingList.KeyOf("Brot"), false)]);

        Assert.False(Assert.Single(_store.GetAll()).Done);
    }

    [Fact]
    public void SetLineMarkets_LastWordWins_SkipsUnknownLines_AndIsSafeToReplay()
    {
        _ = _store.AddOwn("Reisnudeln");
        _ = _store.AddOwn("Brot");
        (string, string?)[] changes = [
            (ShoppingList.KeyOf("Reisnudeln"), "node/1"),
            (ShoppingList.KeyOf("Reisnudeln"), "way/2"),
            (ShoppingList.KeyOf("Weg"), "node/1"),
            ("", "node/1"),
        ];

        Assert.Equal(1, _store.SetLineMarkets(changes));
        Assert.Equal(1, _store.SetLineMarkets(changes));

        Assert.Equal(["way/2", null], _store.GetAll().Select(e => e.MarketId));
    }

    [Fact]
    public void SetLineMarkets_EmptyMarket_MeansAnywhere()
    {
        _ = _store.AddOwn("Reisnudeln");
        _ = _store.SetLineMarket(ShoppingList.KeyOf("Reisnudeln"), "node/1");

        _ = _store.SetLineMarkets([(ShoppingList.KeyOf("Reisnudeln"), " ")]);

        Assert.Null(Assert.Single(_store.GetAll()).MarketId);
    }

    [Fact]
    public void AddOwnOffline_AddsEachDeviceIdOnce()
    {
        (string, string)[] items = [("3f2b9c1e-0000-4000-8000-000000000001", "  Brot  "), ("3f2b9c1e-0000-4000-8000-000000000002", "Milch")];

        _ = _store.AddOwnOffline(items, "Kim");
        _ = _store.AddOwnOffline(items, "Kim");

        var all = _store.GetAll();
        Assert.Equal(["Brot", "Milch"], all.Select(e => e.Name));
        Assert.All(all, e => Assert.StartsWith(ShoppingListStore.OfflineIdPrefix, e.Id, StringComparison.Ordinal));
        Assert.All(all, e => Assert.Equal("Kim", e.AddedBy));
    }

    [Fact]
    public void AddOwnOffline_SkipsBadIds_AndEmptyNames_AndCutsLongNames()
    {
        _ = _store.AddOwnOffline([
            ("short", "Brot"),
            ("has spaces in it", "Milch"),
            ("abcdefgh-1", "   "),
            ("abcdefgh-2", new string('x', ShoppingListStore.MaxNameLength + 20)),
        ]);

        var entry = Assert.Single(_store.GetAll());
        Assert.Equal(ShoppingListStore.MaxNameLength, entry.Name.Length);
    }

    [Fact]
    public void AddOwnOffline_TakesTheDepartmentPerItem_AndReturnsOnlyNewIds()
    {
        (string, string)[] items = [("abcdefgh-1", "Erbsen"), ("abcdefgh-2", "Brot")];
        static string? DepartmentOf((string Id, string Name) item)
        {
            return item.Id == "abcdefgh-1" ? "frozen" : null;
        }

        var first = _store.AddOwnOffline(items, department: DepartmentOf);
        var again = _store.AddOwnOffline(items, department: DepartmentOf);

        Assert.Equal(["abcdefgh-1", "abcdefgh-2"], first);
        Assert.Empty(again);
        Assert.Equal(["frozen", null], _store.GetAll().Select(e => e.Department));
    }
}

/// <summary>The sync endpoint and the offline page.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private async Task<HttpResponseMessage> SyncAsync(IEnumerable<(string Key, string Done)> changes, bool withToken = true)
    {
        var fields = new List<KeyValuePair<string, string>>();
        if (withToken)
        {
            var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
            fields.Add(new("__RequestVerificationToken", TokenPattern().Match(html).Groups[1].Value));
        }

        foreach (var (key, done) in changes)
        {
            fields.Add(new("key", key));
            fields.Add(new("done", done));
        }

        using var form = new FormUrlEncodedContent(fields);
        return await _client.PostAsync(new Uri(ShoppingEndpoints.SyncPath, UriKind.Relative), form);
    }

    [Fact]
    public async Task Sync_SetsExplicitStates_AndReplayDoesNotFlipBack()
    {
        _ = _list.AddOwn("Brot");
        _ = _list.AddOwn("Milch");
        (string, string)[] changes = [(ShoppingList.KeyOf("Brot"), "true"), (ShoppingList.KeyOf("Milch"), "false")];

        var first = await SyncAsync(changes);
        var again = await SyncAsync(changes);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal([true, false], _list.GetAll().Select(e => e.Done));
    }

    [Fact]
    public async Task Sync_AddsOwnLinesTypedInOffline_Once()
    {
        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
        var token = TokenPattern().Match(html).Groups[1].Value;
        async Task<HttpResponseMessage> PostAsync()
        {
            using var form = new FormUrlEncodedContent([
                new("__RequestVerificationToken", token),
                new("ownId", "a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d"),
                new("ownName", "Hafermilch"),
            ]);
            return await _client.PostAsync(new Uri(ShoppingEndpoints.SyncPath, UriKind.Relative), form);
        }

        var first = await PostAsync();
        var again = await PostAsync();

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal("Hafermilch", Assert.Single(_list.GetAll()).Name);
    }

    [Fact]
    public async Task Sync_WithOwnIdWithoutName_IsRejected()
    {
        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TokenPattern().Match(html).Groups[1].Value,
            ["ownId"] = "a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d",
        });

        var resp = await _client.PostAsync(new Uri(ShoppingEndpoints.SyncPath, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_list.GetAll());
    }

    [Fact]
    public async Task Sync_WithoutToken_IsRejected()
    {
        _ = _list.AddOwn("Brot");

        var resp = await SyncAsync([(ShoppingList.KeyOf("Brot"), "true")], withToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.False(Assert.Single(_list.GetAll()).Done);
    }

    [Fact]
    public async Task Sync_WithMismatchedFields_IsRejected()
    {
        _ = _list.AddOwn("Brot");
        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TokenPattern().Match(html).Groups[1].Value,
            ["key"] = ShoppingList.KeyOf("Brot"),
        });

        var resp = await _client.PostAsync(new Uri(ShoppingEndpoints.SyncPath, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task ShoppingPage_CarriesWhatOfflineTickingNeeds()
    {
        _ = _list.AddOwn("Brot");

        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));

        Assert.Contains("data-shop-pending", html, StringComparison.Ordinal);
        Assert.Contains("data-shop-queued", html, StringComparison.Ordinal);
        Assert.Contains("action=\"/shopping/tick\"", html, StringComparison.Ordinal);
        Assert.Contains("js/offline", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OfflinePage_OffersShoppingList_AndStoredRecipes()
    {
        var html = await _client.GetStringAsync(new Uri("/offline", UriKind.Relative));

        Assert.Contains("href=\"/shopping\"", html, StringComparison.Ordinal);
        Assert.Contains("data-offline-recipes", html, StringComparison.Ordinal);
    }
}
