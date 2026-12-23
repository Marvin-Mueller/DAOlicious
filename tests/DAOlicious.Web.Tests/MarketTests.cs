using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the markets file, favourites and the loader arguments.</summary>
public sealed class MarketStoreTests : IDisposable
{
    internal const string SampleJson = """
        {"loadedAt":"2026-12-07T08:00:00+00:00","radiusM":3000,"markets":[
          {"id":"node/1","chain":"migros","name":"Migros Limmatplatz","address":"Limmatstrasse 152, 8005 Zürich",
           "openingHours":"Mo-Sa 08:00-20:00","lat":47.384,"lon":8.531,"distanceM":850,
           "hours":[{"day":0,"from":"08:00","to":"20:00"},{"day":5,"from":"08:00","to":"20:00"}],"hoursComplete":true,
           "hints":[{"line":"aha!","kinds":["lactose","gluten"]}]},
          {"id":"way/2","chain":"coop","name":"Coop City","address":"","openingHours":"","lat":47.38,"lon":8.54,"distanceM":1200}
        ]}
        """;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-markets-" + Guid.NewGuid().ToString("N"));
    private readonly MarketStore _store;

    public MarketStoreTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _store = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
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
    public void Missing_Or_Broken_File_IsNull()
    {
        Assert.Null(_store.Snapshot());
        File.WriteAllText(_store.MarketsPath, "{kaputt");
        Assert.Null(_store.Snapshot());
        Assert.Empty(_store.Favourites());
    }

    [Fact]
    public void Reads_Markets_AndTogglesFavourites()
    {
        File.WriteAllText(_store.MarketsPath, SampleJson);

        var snapshot = Assert.IsType<MarketSnapshot>(_store.Snapshot());
        Assert.Equal(["node/1", "way/2"], snapshot.Markets.Select(m => m.Id));
        Assert.Equal("Mo-Sa 08:00-20:00", snapshot.Markets[0].OpeningHours);
        Assert.True(snapshot.Markets[0].HoursComplete);
        Assert.Equal(new MarketHours(5, "08:00", "20:00"), snapshot.Markets[0].Hours![1]);
        // Files from before "open now" have no intervals: the page falls back to the raw text.
        Assert.False(snapshot.Markets[1].HoursComplete);
        Assert.Empty(snapshot.Markets[1].Hours!);

        // A broken entry is dropped and the hours count as incomplete (raw text, not "closed").
        File.WriteAllText(_store.MarketsPath, SampleJson.Replace(
            "{\"day\":5,\"from\":\"08:00\",\"to\":\"20:00\"}", "{\"day\":9,\"from\":\"08:00\",\"to\":\"20:00\"}", StringComparison.Ordinal));
        File.SetLastWriteTimeUtc(_store.MarketsPath, DateTime.UtcNow.AddMinutes(1));
        var broken = _store.Snapshot()!.Markets[0];
        Assert.False(broken.HoursComplete);
        _ = Assert.Single(broken.Hours!);
        File.WriteAllText(_store.MarketsPath, SampleJson);

        _store.ToggleFavourite("way/2");
        _store.ToggleFavourite("node/999");
        Assert.Equal(["way/2"], _store.Favourites().Select(m => m.Id));

        _store.ToggleFavourite("way/2");
        Assert.Empty(_store.Favourites());
    }

    [Fact]
    public void NullFields_AreReadAsEmpty()
    {
        File.WriteAllText(_store.MarketsPath, """
            {"radiusM":3000,"markets":[{"id":"node/1","name":"Volg","chain":null,"address":null,"lat":47.0,"lon":8.0,"distanceM":10}]}
            """);

        var market = Assert.Single(_store.Snapshot()!.Markets);

        Assert.Equal("", market.Address);
        Assert.Equal("", market.OpeningHours);
        Assert.Equal("", market.Chain);
        Assert.Empty(market.Hints!);
    }

    [Fact]
    public void Hints_KeepOnlyKnownKinds_AndNamedLines()
    {
        File.WriteAllText(_store.MarketsPath, """
            {"radiusM":3000,"markets":[{"id":"node/1","name":"Migros","chain":"migros","address":"","openingHours":"",
              "lat":47.0,"lon":8.0,"distanceM":10,"hints":[
                {"line":"aha!","kinds":["lactose","histamine"]},{"line":"","kinds":["gluten"]},
                {"line":"X","kinds":["histamine"]},{"line":"Y","kinds":null}]}]}
            """);

        var hint = Assert.Single(Assert.Single(_store.Snapshot()!.Markets).Hints!);

        Assert.Equal("aha!", hint.Line);
        Assert.Equal([MarketHint.Lactose], hint.Kinds);
    }

    [Fact]
    public void Favourites_SurviveLoadingElsewhere_AndCanStillBeRemoved()
    {
        File.WriteAllText(_store.MarketsPath, SampleJson);
        _store.ToggleFavourite("node/1");

        File.WriteAllText(_store.MarketsPath, """{"radiusM":3000,"markets":[]}""");
        File.SetLastWriteTimeUtc(_store.MarketsPath, DateTime.UtcNow.AddMinutes(1));

        var kept = Assert.Single(_store.Favourites());
        Assert.Equal("Migros Limmatplatz", kept.Name);
        Assert.Contains("node/1", _store.FavouriteIds());

        _store.ToggleFavourite("node/1");
        Assert.Empty(_store.Favourites());
    }

    [Fact]
    public async Task Throttle_AsksOverpassOnlyOncePerMinute_ForTheSameSearch()
    {
        var clock = new ManualTimeProvider();
        var inner = new CountingLoader();
        using var loader = new ThrottledMarketLoader(inner, clock);

        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(47.301, 8.499), CancellationToken.None));
        Assert.Equal(1, inner.Calls);

        clock.Advance(ThrottledMarketLoader.MinInterval);
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        Assert.Equal(2, inner.Calls);
    }

    [Fact]
    public async Task Throttle_AllowsANewAttemptSoonAfterAFailure()
    {
        var clock = new ManualTimeProvider();
        var inner = new CountingLoader { Result = MarketLoad.Failed };
        using var loader = new ThrottledMarketLoader(inner, clock);

        Assert.Equal(MarketLoad.Failed, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        Assert.Equal(MarketLoad.Failed, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        Assert.Equal(1, inner.Calls);

        inner.Result = MarketLoad.Loaded;
        clock.Advance(ThrottledMarketLoader.MinGap);
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        Assert.Equal(2, inner.Calls);
    }

    [Fact]
    public async Task Throttle_ASearchSomewhereElse_WaitsForTheGap_ThenGoesThrough()
    {
        var clock = new ManualTimeProvider();
        var inner = new CountingLoader();
        using var loader = new ThrottledMarketLoader(inner, clock);

        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(MarketLoad.TooSoon, await loader.LoadAsync(new MarketSearch(46.9, 7.4), CancellationToken.None));
        Assert.Equal(1, inner.Calls);

        clock.Advance(ThrottledMarketLoader.MinGap);
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(46.9, 7.4), CancellationToken.None));
        clock.Advance(ThrottledMarketLoader.MinGap);
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(46.9, 7.4, 12000), CancellationToken.None));
        clock.Advance(ThrottledMarketLoader.MinGap);
        Assert.Equal(MarketLoad.Loaded, await loader.LoadAsync(new MarketSearch(46.9, 7.4, 12000, FromMap: true), CancellationToken.None));
        Assert.Equal(4, inner.Calls);
    }

    [Fact]
    public async Task Throttle_AnswersTooSoon_WhileALoadRuns()
    {
        var inner = new CountingLoader { Gate = new TaskCompletionSource() };
        using var loader = new ThrottledMarketLoader(inner, new ManualTimeProvider());

        var first = loader.LoadAsync(new MarketSearch(47.3, 8.5), CancellationToken.None);
        Assert.Equal(MarketLoad.TooSoon, await loader.LoadAsync(new MarketSearch(46.9, 7.4), CancellationToken.None));
        inner.Gate.SetResult();
        Assert.Equal(MarketLoad.Loaded, await first);
    }

    [Fact]
    public void Favourites_KeepNoDistance()
    {
        File.WriteAllText(_store.MarketsPath, SampleJson);
        _store.ToggleFavourite("node/1");
        File.WriteAllText(_store.MarketsPath, """{"radiusM":3000,"markets":[]}""");
        File.SetLastWriteTimeUtc(_store.MarketsPath, DateTime.UtcNow.AddMinutes(1));

        Assert.Null(Assert.Single(_store.Favourites()).DistanceM);
    }

    private sealed class CountingLoader : IMarketLoader
    {
        public int Calls { get; private set; }

        public MarketLoad Result { get; set; } = MarketLoad.Loaded;

        public TaskCompletionSource? Gate { get; init; }

        public async Task<MarketLoad> LoadAsync(MarketSearch search, CancellationToken ct)
        {
            Calls++;
            if (Gate is not null)
            {
                await Gate.Task;
            }

            return Result;
        }
    }

    [Fact]
    public void Arguments_UseInvariantCulture_AndNoShell()
    {
        var args = PythonMarketLoader.Arguments(new MarketSearch(47.3769, 8.5417, 99999, FromMap: true), "/data/markets.json");

        Assert.Equal(["-m", "daolicious_ingest.markets", "--lat", "47.3769", "--lon", "8.5417", "--radius", "25000", "--origin", "map", "--out", "/data/markets.json"], args);
        Assert.True(PythonMarketLoader.IsValidLocation(47.3, 8.5));
        Assert.False(PythonMarketLoader.IsValidLocation(91, 8.5));
        Assert.False(PythonMarketLoader.IsValidLocation(double.NaN, 8.5));
    }
}

/// <summary>Integration tests: markets page, loading, favourites on the shopping list.</summary>
public sealed partial class MarketEndpointsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-markets-int-" + Guid.NewGuid().ToString("N"));
    private readonly MarketStore _markets;
    private readonly FakeMarketLoader _loader;
    private readonly ShoppingListStore _list;
    private readonly MarketFactory _factory;
    private readonly HttpClient _client;

    public MarketEndpointsTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _markets = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
        _loader = new FakeMarketLoader(_markets);
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _factory = new MarketFactory(_dir, _markets, _loader, _list);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    private Task<HttpResponseMessage> PostAsync(string action, Dictionary<string, string> fields) =>
        PostFieldsAsync(action, fields);

    /// <summary>Posts form fields that may repeat a name (one row per item, like the receipt check).</summary>
    private async Task<HttpResponseMessage> PostFieldsAsync(string action, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var html = await _client.GetStringAsync(new Uri(MarketEndpoints.PagePath, UriKind.Relative));
        using var form = new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", TokenPattern().Match(html).Groups[1].Value)]);
        return await _client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    private async Task<string> PageAsync(string path) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(path, UriKind.Relative)));

    [Fact]
    public async Task EmptyPage_ExplainsWhatToDo()
    {
        var html = await PageAsync(MarketEndpoints.PagePath);

        Assert.Contains("Noch keine Märkte geladen", html, StringComparison.Ordinal);
        Assert.Contains("data-geolocate", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Load_TooSoon_AsksToWaitAMoment()
    {
        _loader.TooSoon = true;

        var resp = await PostAsync("/shopping/markets/load", new() { ["lat"] = "47.38", ["lon"] = "8.54" });

        Assert.Equal($"{MarketEndpoints.PagePath}?error=warten", resp.Headers.Location?.OriginalString);
        Assert.Contains("Einen Moment", await PageAsync($"{MarketEndpoints.PagePath}?error=warten"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MapSearch_ShowsNoDistances_AndSaysWhenTheListIsCut()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, """
            {"loadedAt":"2026-12-07T08:00:00+00:00","radiusM":25000,"origin":"map","truncated":true,"markets":[
              {"id":"node/7","chain":"coop","name":"Coop Bern","address":"Bahnhofplatz 1, 3011 Bern","openingHours":"",
               "lat":46.95,"lon":7.44,"distanceM":null}]}
            """);

        var page = await PageAsync(MarketEndpoints.PagePath);

        Assert.Contains("Bahnhofplatz 1, 3011 Bern", page, StringComparison.Ordinal);
        Assert.DoesNotContain("3011 Bern · ", page, StringComparison.Ordinal);
        Assert.DoesNotContain(" km\"", page, StringComparison.Ordinal);
        Assert.Contains("Zoome hinein", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Favourites_StayOnThePage_WhenNoMarketsAreLoaded()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("way/2");
        File.Delete(_markets.MarketsPath);

        var page = await PageAsync(MarketEndpoints.PagePath);

        Assert.Contains("Coop City", page, StringComparison.Ordinal);
        Assert.Contains("id=\"market-way-2\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Noch keine Märkte geladen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Load_FromTheMap_PassesTheRadius_AndThePageCarriesTheMap()
    {
        var resp = await PostAsync("/shopping/markets/load", new() { ["lat"] = "47.05", ["lon"] = "8.31", ["radius"] = "12000", ["origin"] = "map" });

        Assert.Equal(MarketEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        Assert.Equal((47.05, 8.31), _loader.Last);
        Assert.Equal(12000, _loader.LastRadius);
        Assert.True(_loader.LastFromMap);
        var page = await PageAsync(MarketEndpoints.PagePath);
        Assert.Contains("data-market-map", page, StringComparison.Ordinal);
        Assert.Contains("\u0022node/1\u0022", page, StringComparison.Ordinal);
        Assert.Contains("id=\"market-node-1\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Load_WithLocation_ShowsMarkets_AndFavouriteGoesToShoppingList()
    {
        var resp = await PostAsync("/shopping/markets/load", new() { ["lat"] = "47.38", ["lon"] = "8.54" });

        Assert.Equal(MarketEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        Assert.Equal((47.38, 8.54), _loader.Last);
        Assert.Equal(MarketRadius.DefaultM, _loader.LastRadius);
        var page = await PageAsync(MarketEndpoints.PagePath);
        Assert.Contains("Migros Limmatplatz", page, StringComparison.Ordinal);
        Assert.Contains("0,9 km", page, StringComparison.Ordinal);
        Assert.Contains("maps.apple.com/?daddr=47.384,8.531", page, StringComparison.Ordinal);
        Assert.Contains("OpenStreetMap", page, StringComparison.Ordinal);
        // Readable hours give a status (fixed clock: Monday 11:00 local), the raw text stays below.
        Assert.Matches("market__hours--open\"[^>]*>.*Offen bis 20:00", page);

        resp = await PostAsync("/shopping/markets/favorite", new() { ["id"] = "node/1", ["zurueck"] = "/shopping" });

        Assert.Equal("/shopping", resp.Headers.Location?.OriginalString);
        _ = _list.AddOwn("Brot");
        var shop = await PageAsync("/shopping");
        Assert.Contains("Migros Limmatplatz", shop, StringComparison.Ordinal);
        Assert.Contains("Mo-Sa 08:00-20:00", shop, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmptyShoppingList_StillLeadsToTheMarkets()
    {
        var html = await PageAsync("/shopping");

        Assert.Contains($"href=\"{MarketEndpoints.PagePath}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChainHints_ShowOnTheShoppingList_OnlyWhileSomethingIsASubstitute()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _ = _list.AddOwn("Brot");
        const string Hint = "Ersatz im Regal: aha! (laktosefrei, glutenfrei)";

        Assert.DoesNotContain(Hint, await PageAsync("/shopping"), StringComparison.Ordinal);
        Assert.Contains(Hint, await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);

        _list.SetRecipe("r1", [new ShoppingEntry("e1", "Hafermilch", 2, "dl", "Milch", ["Luca"], false, "r1", "Rösti", false)]);

        Assert.Contains(Hint, await PageAsync("/shopping"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("abc", "8.5")]
    [InlineData("95", "8.5")]
    public async Task Load_WithoutValidLocation_AsksForIt(string lat, string lon)
    {
        var resp = await PostAsync("/shopping/markets/load", new() { ["lat"] = lat, ["lon"] = lon });

        Assert.Equal($"{MarketEndpoints.PagePath}?error=ort", resp.Headers.Location?.OriginalString);
        Assert.Null(_loader.Last);
    }

    [Fact]
    public async Task Load_Failure_ShowsError()
    {
        _loader.Fail = true;

        var resp = await PostAsync("/shopping/markets/load", new() { ["lat"] = "47.38", ["lon"] = "8.54" });

        Assert.Equal($"{MarketEndpoints.PagePath}?error=laden", resp.Headers.Location?.OriginalString);
        Assert.Contains("Märkte konnten nicht geladen werden", await PageAsync(resp.Headers.Location!.OriginalString), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Favourite_WithoutAntiforgeryToken_IsRejected()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = "node/1" });

        var resp = await _client.PostAsync(new Uri("/shopping/markets/favorite", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_markets.Favourites());
    }

    internal sealed class FakeMarketLoader(MarketStore store) : IMarketLoader
    {
        public (double, double)? Last { get; private set; }

        public int LastRadius { get; private set; }

        public bool LastFromMap { get; private set; }

        public bool Fail { get; set; }

        public async Task<MarketLoad> LoadAsync(MarketSearch search, CancellationToken ct)
        {
            Last = (search.Lat, search.Lon);
            LastRadius = search.RadiusM;
            LastFromMap = search.FromMap;
            if (!Fail && !TooSoon)
            {
                await File.WriteAllTextAsync(store.MarketsPath, MarketStoreTests.SampleJson, ct);
            }

            return (TooSoon, Fail) switch
            {
                (true, _) => MarketLoad.TooSoon,
                (_, true) => MarketLoad.Failed,
                _ => MarketLoad.Loaded,
            };
        }

        public bool TooSoon { get; set; }
    }

    /// <summary>Monday 2030-01-07, 11:00 in Zurich: "open now" does not depend on when the test runs.</summary>
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2030, 1, 7, 10, 0, 0, TimeSpan.Zero);
    }

    private sealed class MarketFactory(string dir, MarketStore markets, IMarketLoader loader, ShoppingListStore list)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // A folder of its own: with this clock the start removes every import draft next to the
            // database as expired, and next to ":memory:" that is the folder all test hosts share.
            _ = builder.UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<ShoppingShareStore>();
                _ = services.RemoveAll<MarketStore>();
                _ = services.RemoveAll<IMarketLoader>();
                _ = services.RemoveAll<TimeProvider>();
                _ = services.AddSingleton<TimeProvider>(new FixedClock());
                _ = services.AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
                _ = services.AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
                _ = services.AddSingleton(new GroupStore(Path.Combine(dir, "groups.json")));
                _ = services.AddSingleton(list);
                _ = services.AddSingleton(new ShoppingShareStore(Path.Combine(dir, "shopping-share.json"), TimeProvider.System));
                _ = services.AddSingleton(markets);
                _ = services.AddSingleton(loader);
                _ = services.RemoveAll<MarketWalkOrderStore>();
                _ = services.AddSingleton(new MarketWalkOrderStore(Path.Combine(dir, MarketWalkOrderStore.FileName)));
                // Paid prices and receipt aliases in the test folder, never in the repository's data folder.
                _ = services.RemoveAll<ShoppingPriceStore>();
                _ = services.AddSingleton(new ShoppingPriceStore(Path.Combine(dir, ShoppingPriceStore.FileName)));
                _ = services.RemoveAll<Shopping.Receipts.ReceiptAliasStore>();
                _ = services.AddSingleton(new Shopping.Receipts.ReceiptAliasStore(Path.Combine(dir, Shopping.Receipts.ReceiptAliasStore.FileName)));
                _ = services.RemoveAll<ShoppingProductStore>();
                _ = services.AddSingleton(new ShoppingProductStore(new Household.HouseholdFolder(dir)));
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
