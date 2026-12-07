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

/// <summary>Unit tests for the household's notes per market.</summary>
public sealed class MarketNoteStoreTests : IDisposable
{
    private static readonly DateTimeOffset Monday = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-market-notes-" + Guid.NewGuid().ToString("N"));
    private readonly MarketNoteStore _store;

    public MarketNoteStoreTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _store = new MarketNoteStore(Path.Combine(_dir, MarketNoteStore.FileName));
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
    public void Missing_Or_Broken_File_HasNoNotes()
    {
        Assert.Empty(_store.ByMarket());
        File.WriteAllText(_store.FilePath, "{kaputt");
        Assert.Empty(_store.For("node/1"));
    }

    [Fact]
    public void Add_KeepsTextAuthorAndTime_OldestFirst_PerMarket()
    {
        Assert.True(_store.Add("node/1", "  Rahm: Kühlregal hinten links\r\nBrot vorne ", "Kim", Monday.AddHours(1)));
        Assert.True(_store.Add("node/1", "Parkplatz hinten", null, Monday));
        Assert.True(_store.Add("way/2", "Glutenfrei im Gang 3", "  ", Monday));

        var notes = _store.For("node/1");
        Assert.Equal(["Parkplatz hinten", "Rahm: Kühlregal hinten links\nBrot vorne"], notes.Select(n => n.Text));
        Assert.Equal([null, "Kim"], notes.Select(n => n.Author));
        Assert.Null(Assert.Single(_store.For("way/2")).Author);
        Assert.Equal(2, _store.ByMarket().Count);
    }

    [Theory]
    [InlineData("node/1", "")]
    [InlineData("node/1", "   ")]
    [InlineData("", "Text")]
    [InlineData(null, "Text")]
    public void Add_RefusesEmptyInput(string? marketId, string text)
    {
        Assert.False(_store.Add(marketId, text, "Kim", Monday));
        Assert.Empty(_store.ByMarket());
    }

    [Fact]
    public void Add_CutsLongText_AndStopsAtTheLimitPerMarket()
    {
        Assert.True(_store.Add("node/1", new string('a', MarketNote.MaxLength + 50), null, Monday));
        Assert.Equal(MarketNote.MaxLength, _store.For("node/1")[0].Text.Length);

        for (var i = 1; i < MarketNote.MaxPerMarket; i++)
        {
            Assert.True(_store.Add("node/1", $"Notiz {i}", null, Monday.AddMinutes(i)));
        }

        Assert.False(_store.Add("node/1", "eine zu viel", null, Monday.AddHours(1)));
        Assert.Equal(MarketNote.MaxPerMarket, _store.For("node/1").Count);
        Assert.True(_store.Add("way/2", "anderer Markt", null, Monday));
    }

    [Fact]
    public void Cut_NeverSplitsAnEmoji()
    {
        var text = new string('a', MarketNote.MaxLength - 1) + "🥛 Milch";

        var clean = MarketNoteStore.Clean(text);

        Assert.Equal(MarketNote.MaxLength - 1, clean.Length);
        Assert.False(char.IsHighSurrogate(clean[^1]));
    }

    [Fact]
    public void Remove_OnlyTheMatchingNoteOfThatMarket()
    {
        _ = _store.Add("node/1", "eins", null, Monday);
        _ = _store.Add("node/1", "zwei", null, Monday.AddMinutes(1));
        var first = _store.For("node/1")[0];

        _store.Remove("way/2", first.Id);
        _store.Remove("node/1", "gibt-es-nicht");
        _store.Remove(null, first.Id);
        Assert.Equal(2, _store.For("node/1").Count);

        _store.Remove("node/1", first.Id);
        Assert.Equal(["zwei"], _store.For("node/1").Select(n => n.Text));
    }

    [Fact]
    public void Notes_SurviveANewStore()
    {
        _ = _store.Add("node/1", "bleibt", "Kim", Monday);

        var again = new MarketNoteStore(_store.FilePath);

        var note = Assert.Single(again.For("node/1"));
        Assert.Equal(("bleibt", "Kim", Monday), (note.Text, note.Author, note.At));
    }
}

/// <summary>Notes through the markets page and on the shopping list.</summary>
public sealed partial class MarketNoteEndpointsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-market-notes-int-" + Guid.NewGuid().ToString("N"));
    private readonly MarketStore _markets;
    private readonly MarketNoteStore _notes;
    private readonly NotesFactory _factory;
    private readonly HttpClient _client;

    public MarketNoteEndpointsTests()
    {
        _ = Directory.CreateDirectory(_dir);
        _markets = new MarketStore(Path.Combine(_dir, "markets.json"), Path.Combine(_dir, "market-favourites.json"));
        File.WriteAllText(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _notes = new MarketNoteStore(Path.Combine(_dir, MarketNoteStore.FileName));
        _factory = new NotesFactory(_dir, _markets, _notes);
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

    private async Task<HttpResponseMessage> PostAsync(string action, Dictionary<string, string> fields)
    {
        var html = await _client.GetStringAsync(new Uri(MarketEndpoints.PagePath, UriKind.Relative));
        fields["__RequestVerificationToken"] = TokenPattern().Match(html).Groups[1].Value;
        using var form = new FormUrlEncodedContent(fields);
        return await _client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    private async Task<string> PageAsync(string path) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(path, UriKind.Relative)));

    [Fact]
    public async Task Favourite_GetsANote_ShownOnTheMarketsPage_AndTheShoppingList()
    {
        _markets.ToggleFavourite("node/1");
        Assert.Contains("Notiz hinzufügen", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);

        var resp = await PostAsync("/einkauf/maerkte/notiz", new() { ["id"] = "node/1", ["text"] = "Laktosefreier Rahm: Kühlregal hinten links" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"{MarketEndpoints.PagePath}?markt=node%2F1", resp.Headers.Location?.OriginalString);
        var note = Assert.Single(_notes.For("node/1"));
        Assert.Null(note.Author); // site password only: nobody signed in
        var page = await PageAsync(MarketEndpoints.PagePath);
        Assert.Contains("Laktosefreier Rahm: Kühlregal hinten links", page, StringComparison.Ordinal);
        Assert.Contains("Notizen zu Migros Limmatplatz", page, StringComparison.Ordinal);
        Assert.Contains("Laktosefreier Rahm: Kühlregal hinten links", await PageAsync(ShoppingEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoNote_ForAMarketThatIsNoFavourite()
    {
        var resp = await PostAsync("/einkauf/maerkte/notiz", new() { ["id"] = "way/2", ["text"] = "geht nicht" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Empty(_notes.ByMarket());
        Assert.DoesNotContain("Notiz hinzufügen", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NotesOfAFormerFavourite_StayHidden_UntilItIsMarkedAgain()
    {
        _markets.ToggleFavourite("node/1");
        _ = _notes.Add("node/1", "Eingang hinten", "Kim", DateTimeOffset.UtcNow);
        _markets.ToggleFavourite("node/1");

        Assert.DoesNotContain("Eingang hinten", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);

        _markets.ToggleFavourite("node/1");
        Assert.Contains("Eingang hinten", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);
        Assert.Contains("Kim · ", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_RemovesTheNote()
    {
        _markets.ToggleFavourite("node/1");
        _ = _notes.Add("node/1", "weg damit", null, DateTimeOffset.UtcNow);
        var id = _notes.For("node/1")[0].Id;

        var resp = await PostAsync("/einkauf/maerkte/notiz/loeschen", new() { ["id"] = "node/1", ["note"] = id });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Empty(_notes.ByMarket());
        // The sheet opens again, so several notes can be deleted in a row.
        Assert.Equal($"{MarketEndpoints.PagePath}?notizen=node%2F1", resp.Headers.Location?.OriginalString);
        Assert.Contains("aria-labelledby=\"notes-market-node-1-title\" data-open", await PageAsync(resp.Headers.Location!.OriginalString), StringComparison.Ordinal);
        Assert.DoesNotContain("data-open", await PageAsync(MarketEndpoints.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OldNote_ShowsItsYear_ThisYearsNoteDoesNot()
    {
        _markets.ToggleFavourite("node/1");
        _ = _notes.Add("node/1", "alt", null, new DateTimeOffset(2019, 3, 4, 12, 0, 0, TimeSpan.Zero));
        _ = _notes.Add("node/1", "neu", null, DateTimeOffset.UtcNow);

        var page = await PageAsync(MarketEndpoints.PagePath);

        Assert.Contains("04.03.2019", page, StringComparison.Ordinal);
        Assert.DoesNotContain($"{DateTime.UtcNow.Year}<", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OddMarketId_RedirectsToThePageTop()
    {
        var resp = await PostAsync("/einkauf/maerkte/notiz/loeschen", new() { ["id"] = "x\"><script>", ["note"] = "1" });

        Assert.Equal(MarketEndpoints.PagePath, resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Note_WithoutAntiforgeryToken_IsRejected()
    {
        _markets.ToggleFavourite("node/1");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = "node/1", ["text"] = "ohne Token" });

        var resp = await _client.PostAsync(new Uri("/einkauf/maerkte/notiz", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_notes.ByMarket());
    }

    private sealed class NotesFactory(string dir, MarketStore markets, MarketNoteStore notes) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<ShoppingShareStore>();
                _ = services.RemoveAll<MarketStore>();
                _ = services.RemoveAll<MarketNoteStore>();
                _ = services.AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
                _ = services.AddSingleton(new ProfileStore(Path.Combine(dir, "profiles.json")));
                _ = services.AddSingleton(new GroupStore(Path.Combine(dir, "groups.json")));
                _ = services.AddSingleton(new ShoppingListStore(Path.Combine(dir, "shopping-list.json")));
                _ = services.AddSingleton(new ShoppingShareStore(Path.Combine(dir, "shopping-share.json"), TimeProvider.System));
                _ = services.AddSingleton(markets);
                _ = services.AddSingleton(notes);
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
