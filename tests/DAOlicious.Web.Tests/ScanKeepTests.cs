using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The camera that stays open (ADR 0098): further pages, and a walk along the shelves.</summary>
public sealed class ScanKeepTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-scan-keep-");
    private readonly FakeRecipeImporter _importer = new();
    private readonly FakeProductQuery _products = new();
    private readonly ImportTestFactory _base;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    /// <summary>The app with an ingest that leaves what a test tells it to.</summary>
    public ScanKeepTests()
    {
        _base = new ImportTestFactory(_importer);
        _app = _base.WithWebHostBuilder(b => b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db")).ConfigureServices(s =>
        {
            _ = s.RemoveAll<IProductQuery>().AddSingleton<IProductQuery>(_products);
            _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            _ = s.RemoveAll<DraftStore>().AddSingleton(new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System));
        }));
        _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _base.Dispose();
        _dir.Dispose();
    }

    private DraftStore Drafts => _app.Services.GetRequiredService<DraftStore>();

    private IImportJobScheduler Jobs => _app.Services.GetRequiredService<IImportJobScheduler>();

    private PantryStore Pantry => _app.Services.GetRequiredService<HouseholdRegistry>().Home.Pantry;

    /// <summary>What the ingest leaves in a scan, in a walk and in a recipe's folder.</summary>
    private void Ingest(string scan, string stock = """{"v":1,"read":[],"foods":[]}""") => _importer.OnExtract = folder =>
    {
        var kind = Path.Combine(folder, "kind.txt");
        var (file, content) = (File.Exists(kind) ? File.ReadAllText(kind) : "") switch
        {
            "scan" => ("scan.json", scan),
            "stock" => ("stock.json", stock),
            _ => ("draft.json", """{"title":"Suppe","ingredients":["1 Karotte"],"instructions":[]}"""),
        };
        File.WriteAllText(Path.Combine(folder, file), content);
    };

    private async Task<HttpResponseMessage> PostPhotoAsync(string address, string? after = null)
    {
        using var token = new StringContent(await _client.TokenAsync(ScanEndpoints.Path));
        using var before = new StringContent(after ?? "");
        using var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { token, PageForm.TokenField }, { before, ScanEndpoints.AfterParam }, { file, "files", "scan.jpg" } };
        return await _client.PostAsync(new Uri(address, UriKind.Relative), form);
    }

    /// <summary>Sends a photo, waits until nothing is at work any more, and returns the scan's id.</summary>
    private async Task<string> ScannedAsync(string? after = null)
    {
        var address = (await PostPhotoAsync(ScanEndpoints.Path, after)).Headers.Location!.OriginalString;
        var id = address["/scan/".Length..address.IndexOf('?', StringComparison.Ordinal)];
        _ = await Jobs.WaitForCompletionAsync(Guid.Parse(address[(address.IndexOf('=', StringComparison.Ordinal) + 1)..]), CancellationToken.None);
        foreach (var job in new[] { Drafts.StockJob(id), Drafts.ScanTargetOf(Drafts.ScanJoined(id) ?? id)?.JobId }.OfType<Guid>())
        {
            _ = await Jobs.WaitForCompletionAsync(job, CancellationToken.None);
        }

        return id;
    }

    private IEnumerable<string> AtHome() => Pantry.All().Select(static p => p.Name).Order(StringComparer.Ordinal);

    private IReadOnlyList<HistoryEntry> Entries() =>
        _app.Services.GetRequiredService<HouseholdRegistry>().Home.History.Recent(TimeProvider.System.GetUtcNow());

    private const string OneShelf = """{"v":1,"kind":"stock","sure":true,"foods":[]}""";

    private const string Rice = """{"v":1,"read":["01.jpg"],"foods":[{"de":"Reis","text":"Reis","amount":"","sure":true}]}""";

    private async Task<string?> ReadAgainAsync(string id)
    {
        _ = await PostPhotoAsync($"/scan/{id}/photos");
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);
        return (await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative))).Headers.Location?.OriginalString;
    }

    private async Task<JsonElement> StateAsync(string id) =>
        JsonElement.Parse(await _client.GetStringAsync(new Uri($"/scan/{id}/state", UriKind.Relative)));

    [Fact]
    public async Task FurtherPage_JoinsTheRecipeBeforeIt_WhichIsReadAgain()
    {
        Ingest("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
        var first = await ScannedAsync();
        var firstDraft = Drafts.ScanTargetOf(first)!.DraftId;
        Assert.Equal("ready", (await StateAsync(first)).GetProperty("phase").GetString());

        Ingest("""{"v":1,"kind":"recipe","sure":true,"foods":[],"continues":true}""");
        var second = await ScannedAsync(first);

        Assert.True(File.Exists(Path.Combine(Drafts.FolderOf(second), "before", "01.jpg")), "the model compares with the photo before");
        var state = await StateAsync(second);
        Assert.Equal("joined", state.GetProperty("phase").GetString());
        Assert.Equal($"/scan/{first}", state.GetProperty("href").GetString());
        Assert.Equal(2, Directory.GetFiles(Path.Combine(Drafts.FolderOf(first), "input")).Length);
        Assert.NotEqual(firstDraft, Drafts.ScanTargetOf(first)!.DraftId);
        Assert.False(Directory.Exists(Drafts.FolderOf(firstDraft)), "the reading of one page must not stay as an open draft");
    }

    /// <summary>Page two may name the cream: a recipe stored from page one alone would be rated without it.</summary>
    [Fact]
    public async Task ACertainPage_IsNotStoredWhileAnotherCanJoin()
    {
        void Reads(string scan, string ingredients)
        {
            Ingest(scan);
            var recognise = _importer.OnExtract!;
            _importer.OnExtract = folder =>
            {
                recognise(folder);
                if (File.Exists(Path.Combine(folder, "draft.json")))
                {
                    File.WriteAllText(Path.Combine(folder, "draft.json"), $$"""{"title":"Suppe","ingredients":[{{ingredients}}],"instructions":[],"sure":true}""");
                }
            };
        }

        Reads("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""", "\"1 Karotte\"");
        var first = await ScannedAsync();
        var firstDraft = Drafts.ScanTargetOf(first)!.DraftId;
        Assert.True(Drafts.Read(firstDraft)!.Sure);
        Assert.False(Drafts.IsSaved(firstDraft), "page one must wait for the pages after it");

        Reads("""{"v":1,"kind":"recipe","sure":true,"foods":[],"continues":true}""", "\"1 Karotte\",\"1 dl Sahne\"");
        _ = await ScannedAsync(first);

        var joined = Drafts.ScanTargetOf(first)!.DraftId;
        Assert.NotEqual(firstDraft, joined);
        Assert.False(Directory.Exists(Drafts.FolderOf(firstDraft)), "the reading of one page must not stay");
        Assert.False(Drafts.IsSaved(joined), "the person checks a scanned recipe, where \"Next page\" is");
        Assert.DoesNotContain(_importer.DraftCalls, static call => call.EndsWith("draft.json", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnotherRecipe_StaysItsOwn()
    {
        Ingest("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
        var first = await ScannedAsync();
        var second = await ScannedAsync(first);

        Assert.Null(Drafts.ScanJoined(second));
        Assert.Equal("ready", (await StateAsync(first)).GetProperty("phase").GetString());
        Assert.Equal("ready", (await StateAsync(second)).GetProperty("phase").GetString());
    }

    [Fact]
    public async Task Walk_PutsAwayWhatIsCertain_AndAsksOnlyForTheRest()
    {
        _ = Pantry.Add("Butter", ShoppingDepartments.Other, new DateOnly(2026, 1, 1));
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""",
            """{"v":1,"read":["01.jpg"],"foods":[{"de":"Butter","text":"Butter","amount":"250 g","sure":true},{"de":"Karotte","text":"Karotte","amount":"3","sure":true},{"de":"Quark","text":"Quark","amount":"","sure":false}]}""");
        var id = await ScannedAsync();
        var state = await StateAsync(id);
        Assert.Equal("stock", state.GetProperty("phase").GetString());
        Assert.Equal(["Butter", "Karotte", "Quark"], state.GetProperty("foods").EnumerateArray().Select(static f => f.GetString()));
        Assert.Equal(["Butter", "Karotte"], AtHome());
        Assert.Equal(1, state.GetProperty("added").GetProperty("count").GetInt32());
        Assert.Equal(1, state.GetProperty("asks").GetInt32());

        var more = await PostPhotoAsync($"/scan/{id}/photos");
        Assert.Equal(HttpStatusCode.OK, more.StatusCode);
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative)));
        Assert.DoesNotContain("value=\"Karotte\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Quark\"", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("value=\"Quark\"[^>]*checked", page);
        Assert.Contains("2 sind schon eingetragen.", page, StringComparison.Ordinal);

        var answer = await _client.PostFormAsync($"/scan/{id}", $"/scan/{id}/stock", [new("food", "Quark"), new("food", "Erfunden")]);
        Assert.Equal("/shopping/pantry", answer.Headers.Location?.OriginalString);
        var home = Pantry.All();
        Assert.Equal(["Butter", "Karotte", "Quark"], AtHome());
        Assert.Equal(2, Assert.Single(Entries()).Changes.Count);
        Assert.Empty(home.Single(p => p.Name == "Butter").Amounts);
        Assert.False(Drafts.IsScan(id), "the photos go once the list is taken over");
    }

    [Fact]
    public async Task Walk_WaitsUnderAtHome_AndReadsAPhotoAgainThatFailed()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var id = await ScannedAsync();
        Assert.Equal(1, (await StateAsync(id)).GetProperty("unread").GetInt32());
        Assert.Contains($"href=\"/scan/{id}\"", await _client.GetStringAsync(new Uri("/shopping/pantry", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Contains("1 Foto konnte ich nicht lesen.", await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative)), StringComparison.Ordinal);

        Ingest("", """{"v":1,"read":["01.jpg"],"foods":[{"de":"Reis","text":"Reis","amount":"","sure":true}]}""");
        _ = await _client.PostFormAsync($"/scan/{id}", $"/scan/{id}/again", [new("again", "1")]);
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);

        Assert.Equal(0, (await StateAsync(id)).GetProperty("unread").GetInt32());
        // All of it is certain: no check, and nothing waits.
        var page = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.EndsWith($"/shopping/pantry?added={Assert.Single(Entries()).Id}", page.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Equal(["Reis"], AtHome());
        Assert.DoesNotContain($"href=\"/scan/{id}\"", await _client.GetStringAsync(new Uri("/shopping/pantry", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Walk_FoodTakenBack_StaysOut_HoweverOftenItIsReadAgain()
    {
        Ingest(OneShelf, Rice);
        var id = await ScannedAsync();
        var entry = Assert.Single(Entries());
        _ = await _client.PostFormAsync("/history", HistoryEndpoints.UndoPath, [new(HistoryEndpoints.IdField, entry.Id)]);
        Assert.Empty(AtHome());

        Ingest(OneShelf, """{"v":1,"read":["01.jpg"],"foods":[{"de":"Reis","text":"Reis","amount":"","sure":true},{"de":"Linsen","text":"Linsen","amount":"","sure":true}]}""");
        _ = await ReadAgainAsync(id);
        Assert.Equal(["Linsen"], AtHome());
        var state = await StateAsync(id);
        Assert.Equal(1, state.GetProperty("added").GetProperty("count").GetInt32());
        Assert.Equal(0, state.GetProperty("asks").GetInt32());
    }

    [Fact]
    public async Task Walk_SortedAsARecipe_TakesBackWhatWentHome()
    {
        Ingest(OneShelf, Rice);
        var id = await ScannedAsync();
        Assert.Equal(["Reis"], AtHome());
        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Recipe))]);
        Assert.Empty(AtHome());

        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Stock))]);
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);
        Assert.Equal(["Reis"], AtHome());
    }

    [Fact]
    public async Task Walk_WithNothingToAsk_LeadsHomeWithItsUndo_WhichAsksWhatThePhotoIs()
    {
        // Salt is at home already, so taking back leaves the walk with a part of what it saw.
        _ = Pantry.Add("Salz", ShoppingDepartments.Other, new DateOnly(2026, 1, 1));
        Ingest(OneShelf, Rice.Replace("}]}", """},{"de":"Salz","text":"Salz","amount":"","sure":true}]}""", StringComparison.Ordinal));
        var id = await ScannedAsync();
        var home = (await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative))).Headers.Location!;
        var entry = Assert.Single(Entries()).Id;
        Assert.Equal($"/shopping/pantry?added={entry}", home.IsAbsoluteUri ? home.PathAndQuery : home.OriginalString);

        var pantry = WebUtility.HtmlDecode(await _client.GetStringAsync(home));
        Assert.Matches($"name=\"back\" value=\"/scan/{id}\\?choose=1\"", pantry);

        var undone = await _client.PostFormAsync("/shopping/pantry", HistoryEndpoints.UndoPath, [new(HistoryEndpoints.IdField, entry), new(HistoryEndpoints.BackField, $"/scan/{id}?choose=1")]);
        Assert.Equal($"/scan/{id}?choose=1", undone.Headers.Location?.OriginalString);
        Assert.Equal(["Salz"], AtHome());

        // Opened again, it does not hide behind the pantry.
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative)));
        Assert.Contains($"/scan/{id}?choose=1", page, StringComparison.Ordinal);
        Assert.DoesNotContain("keine Lebensmittel erkannt", page, StringComparison.Ordinal);
        Assert.DoesNotContain("schon zu Hause eingetragen", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public async Task Walk_FoodThatWasAtHomeAndIsUsedUp_StaysOutAndIsNotAsked(string sure)
    {
        _ = Pantry.Add("Reis", ShoppingDepartments.Other, new DateOnly(2026, 1, 1));
        Ingest(OneShelf, Rice.Replace("\"sure\":true", $"\"sure\":{sure}", StringComparison.Ordinal));
        var id = await ScannedAsync();
        Assert.Empty(Entries());

        Assert.True(Pantry.UseUp(Assert.Single(Pantry.All()).Key));
        _ = await ReadAgainAsync(id);
        Assert.Empty(AtHome());
        Assert.Equal(0, (await StateAsync(id)).GetProperty("asks").GetInt32());
    }

    [Fact]
    public async Task Walk_ThatWasAShoppingListBefore_LeavesTheListAlone()
    {
        Ingest(OneShelf, Rice);
        var id = await ScannedAsync();
        var household = _app.Services.GetRequiredService<HouseholdRegistry>().Home;
        _ = household.Record(HistorySource.Scan, TimeProvider.System.GetUtcNow(), () => household.ShoppingList.AddOwn([("Milch", null)], null), null, group: () => "scan:" + id);
        Assert.Equal(2, Entries().Count);

        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Recipe))]);
        Assert.Empty(AtHome());
        Assert.Equal("Milch", Assert.Single(household.ShoppingList.GetAll()).Name);
    }

    [Fact]
    public async Task Walk_InANewHousehold_BringsTheWayToAtHome()
    {
        var list = new Uri(ShoppingEndpoints.PagePath, UriKind.Relative);
        Assert.DoesNotContain("data-tour=\"shop-views\"", await _client.GetStringAsync(list), StringComparison.Ordinal);
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");

        _ = await ScannedAsync();

        Assert.Contains("data-tour=\"shop-views\"", await _client.GetStringAsync(list), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Walk_TakesInAShelfPhotographedBeforeItWasKnown()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var first = await ScannedAsync();
        var second = await ScannedAsync(first);

        Assert.Equal("joined", (await StateAsync(second)).GetProperty("phase").GetString());
        Assert.Equal(first, Drafts.ScanJoined(second));
        Assert.Equal(2, Drafts.StockPhotos(first));
        Assert.Equal([first], Drafts.OpenStocks());
    }

    [Fact]
    public async Task Walk_TakesInAThirdShelf_TakenRightAfterTheSecond()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var first = await ScannedAsync();
        var second = await ScannedAsync(first);
        var third = await ScannedAsync(second);
        Assert.Equal(first, Drafts.ScanJoined(third));
        Assert.Equal(3, Drafts.StockPhotos(first));

        // Sent before the first was recognised, it names a scan that joins only later.
        await File.WriteAllTextAsync(Path.Combine(Drafts.FolderOf(third), "after.txt"), second);
        Assert.Equal(first, Drafts.JoinPages(third, ScanKind.Stock));
        Assert.Equal([first], Drafts.OpenStocks());
    }

    [Fact]
    public async Task Walk_SortedAsARecipe_IsReadAsOne_AndCanGoOnLater()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""",
            """{"v":1,"read":["01.jpg"],"foods":[{"de":"Reis","text":"Reis","amount":"","sure":true}]}""");
        var id = await ScannedAsync();
        await using var photo = new MemoryStream([1]);
        _ = await Drafts.AddStockPhotoAsync(id, new DraftFile("a.jpg", "image/jpeg", photo), CancellationToken.None);
        _ = Drafts.AddStockCode(id, "2000000000015");
        var pages = 0;
        var read = _importer.OnExtract!;
        _importer.OnExtract = folder =>
        {
            pages = Directory.GetFiles(Path.Combine(folder, "input")).Length;
            read(folder);
        };

        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Recipe))]);
        _ = await Jobs.WaitForCompletionAsync(Drafts.ScanTargetOf(id)!.JobId, CancellationToken.None);

        var state = await StateAsync(id);
        Assert.Equal("ready", state.GetProperty("phase").GetString());
        Assert.Equal($"/import/draft/{Drafts.ScanTargetOf(id)!.DraftId}", state.GetProperty("href").GetString());
        Assert.Equal(1, pages);
        Assert.Empty(Drafts.OpenStocks());

        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Stock))]);
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);
        Assert.Equal([id], Drafts.OpenStocks());
        Assert.Equal(["2000000000015"], Drafts.StockCodes(id));
        Assert.Equal(["Reis"], Drafts.StockFoods(id).Select(static f => f.German));
    }

    [Fact]
    public async Task ReadingThatStillRuns_IsDropped_WhenThePhotoShowsAShelf()
    {
        Ingest("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
        var id = await ScannedAsync();
        string draft;
        using (await _app.Services.GetRequiredService<ImportJobScheduler>().TakeTurnAsync(CancellationToken.None))
        {
            _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Menu))]);
            var target = Drafts.ScanTargetOf(id)!;
            draft = target.DraftId;
            Assert.False(Drafts.IsSuperseded(draft));
            _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Stock))]);
            Assert.True(Drafts.IsSuperseded(draft));
        }

        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);
        Assert.False(Directory.Exists(Drafts.FolderOf(draft)), "the wrong reading must not stay as an open draft");
        Assert.Equal("stock", (await StateAsync(id)).GetProperty("phase").GetString());
    }

    [Fact]
    public async Task FirstPage_IsAtWork_WhileTheNextOneJoinsIt()
    {
        Ingest("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
        var first = await ScannedAsync();
        var address = "";
        using (await _app.Services.GetRequiredService<ImportJobScheduler>().TakeTurnAsync(CancellationToken.None))
        {
            address = (await PostPhotoAsync(ScanEndpoints.Path, first)).Headers.Location!.OriginalString;
            var second = address["/scan/".Length..address.IndexOf('?', StringComparison.Ordinal)];
            Assert.Equal("ready", (await StateAsync(first)).GetProperty("phase").GetString());
            // What the worker writes first of all when the pages belong together.
            await File.WriteAllTextAsync(Path.Combine(Drafts.FolderOf(second), "joined.txt"), first);
            Assert.Equal("working", (await StateAsync(first)).GetProperty("phase").GetString());
        }

        _ = await Jobs.WaitForCompletionAsync(Guid.Parse(address[(address.IndexOf('=', StringComparison.Ordinal) + 1)..]), CancellationToken.None);
        Assert.NotEqual("working", (await StateAsync(first)).GetProperty("phase").GetString());
    }

    [Theory]
    [InlineData("""{"v":1,"read":["01.jpg"],"foods":[{"de":"Butter","text":"Butter","amount":"","sure":true}]}""")]
    [InlineData("""{"v":1,"read":["01.jpg"],"foods":[]}""")]
    public async Task Walk_WithNothingNew_EndsWithOneTap(string stock)
    {
        _ = Pantry.Add("Butter", ShoppingDepartments.Other, new DateOnly(2026, 1, 1));
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""", stock);
        var id = await ScannedAsync();
        Assert.Matches($"action=\"/scan/{id}/stock\"[\\s\\S]*Fertig", await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative)));

        _ = await _client.PostFormAsync($"/scan/{id}", $"/scan/{id}/stock", []);
        Assert.False(Drafts.IsScan(id));
        Assert.Equal(["Butter"], Pantry.All().Select(static p => p.Name));
        Assert.DoesNotContain("Vorräte prüfen", WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping/pantry", UriKind.Relative))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Walk_SortedAsSomethingElseMeanwhile_RefusesWhatIsStillSent()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var id = await ScannedAsync();
        _ = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", nameof(ScanKind.Recipe))]);

        var photo = await PostPhotoAsync($"/scan/{id}/photos");
        var code = await _client.PostFormAsync(ScanEndpoints.Path, $"/scan/{id}/codes", [new("code", "2000000000015")]);
        foreach (var response in new[] { photo, code })
        {
            var answer = JsonElement.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(answer.GetProperty("refused").GetBoolean());
            Assert.NotEqual("stock", answer.GetProperty("phase").GetString());
        }
    }

    [Fact]
    public async Task Walk_StopsAtItsLimit()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var id = await ScannedAsync();
        await using var photo = new MemoryStream([1]);
        for (var i = Drafts.StockPhotos(id); i < DraftStore.MaxStockPhotos; i++)
        {
            Assert.Equal(StockAdd.Taken, await Drafts.AddStockPhotoAsync(id, new DraftFile("a.jpg", "image/jpeg", photo), CancellationToken.None));
        }

        var answer = JsonElement.Parse(await (await PostPhotoAsync($"/scan/{id}/photos")).Content.ReadAsStringAsync());
        Assert.True(answer.GetProperty("full").GetBoolean());
        Assert.True(answer.GetProperty("refused").GetBoolean());
        Assert.Equal(DraftStore.MaxStockPhotos, Drafts.StockPhotos(id));
    }

    [Fact]
    public async Task Walk_SaysThatTheDayIsFull_AlsoWhenAskedLater()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        var id = await ScannedAsync();
        Assert.False((await StateAsync(id)).GetProperty("full").GetBoolean());
        while (Drafts.CountRescan())
        {
            // Uses up what is left of the day.
        }

        var answer = JsonElement.Parse(await (await PostPhotoAsync($"/scan/{id}/photos")).Content.ReadAsStringAsync());
        Assert.True(answer.GetProperty("refused").GetBoolean());
        Assert.True((await StateAsync(id)).GetProperty("full").GetBoolean());
        Assert.Equal(1, Drafts.StockPhotos(id));
    }

    [Fact]
    public async Task Walk_WaitsForItsBarcodes_AndNamesTheOneNobodyKnows()
    {
        const string known = "2000000000015";
        const string unknown = "2000000000022";
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""",
            """{"v":1,"read":["01.jpg"],"foods":[{"de":"Reis","text":"Reis","amount":"","sure":true}]}""");
        var id = await ScannedAsync();
        var page = new Uri($"/scan/{id}", UriKind.Relative);
        // The lookups wait behind another ingest.
        using (await _app.Services.GetRequiredService<ImportJobScheduler>().TakeTurnAsync(CancellationToken.None))
        {
            foreach (var code in new[] { known, unknown })
            {
                Assert.Equal(HttpStatusCode.OK, (await _client.PostFormAsync(ScanEndpoints.Path, $"/scan/{id}/codes", [new("code", code)])).StatusCode);
            }

            Assert.DoesNotContain("stock-check", await _client.GetStringAsync(page), StringComparison.Ordinal);
            Assert.Equal(0, (await StateAsync(id)).GetProperty("asks").GetInt32());
            var early = await _client.PostFormAsync(ScanEndpoints.Path, $"/scan/{id}/stock", [new("food", "Reis")]);
            Assert.Equal($"/scan/{id}", early.Headers.Location?.OriginalString);
            Assert.True(Drafts.IsStock(id), "a page left open must not drop what is still looked up");
            _products.Add(new ProductReadModel(known, "Linsensuppe", "Hof", "400 g", ProductState.Ok, [], [], [], [], false, null, TimeProvider.System.GetUtcNow()));
        }

        foreach (var job in Jobs.Recent(int.MaxValue).Where(static j => j.Kind == ImportJobKind.Product))
        {
            _ = await Jobs.WaitForCompletionAsync(job.Id, CancellationToken.None);
        }

        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(page));
        Assert.Equal(["Linsensuppe", "Reis"], AtHome());
        Assert.Equal(1, (await StateAsync(id)).GetProperty("asks").GetInt32());
        Assert.Contains("Produkt nicht gefunden", html, StringComparison.Ordinal);
        Assert.Matches($"name=\"code\" value=\"{unknown}\"", html);
        Assert.DoesNotContain($"name=\"code\" value=\"{known}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Walk_ReadsAPhotoThatArrivesWhileTheReadingEnds()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""", """{"v":1,"read":["01.jpg"],"foods":[]}""");
        var id = await ScannedAsync();
        using var looked = new SemaphoreSlim(0);
        using var goOn = new SemaphoreSlim(0);
        var runs = 0;
        _importer.OnExtract = folder =>
        {
            var seen = Directory.GetFiles(Path.Combine(folder, "input")).Select(static p => $"\"{Path.GetFileName(p)}\"").ToList();
            if (Interlocked.Increment(ref runs) == 1)
            {
                _ = looked.Release();
                Assert.True(goOn.Wait(TimeSpan.FromSeconds(30)));
            }

            File.WriteAllText(Path.Combine(folder, "stock.json"), $$"""{"v":1,"read":[{{string.Join(',', seen)}}],"foods":[]}""");
        };

        _ = await PostPhotoAsync($"/scan/{id}/photos");
        Assert.True(await looked.WaitAsync(TimeSpan.FromSeconds(30)));
        _ = await PostPhotoAsync($"/scan/{id}/photos");
        _ = goOn.Release();
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);

        Assert.Equal(2, runs);
        Assert.Equal(0, Drafts.StockUnread(id));
    }

    [Fact]
    public async Task Walk_IsNoRecentImport()
    {
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""");
        _ = await ScannedAsync();
        Assert.Contains(Jobs.Recent(10), static j => j.Kind == ImportJobKind.TakeStock);
        Assert.DoesNotContain("Vorräte werden erkannt", WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ScanEndpoints.Path, UriKind.Relative))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownScan_IsGone_AndTakesNothing()
    {
        const string id = "0123456789abcdef0123456789abcdef";
        Assert.Equal("gone", (await StateAsync(id)).GetProperty("phase").GetString());
        Assert.Equal("gone", JsonElement.Parse(await (await PostPhotoAsync($"/scan/{id}/photos")).Content.ReadAsStringAsync()).GetProperty("phase").GetString());
    }
}
