using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DAOlicious.Data;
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
    private readonly ImportTestFactory _base;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    /// <summary>The app with an ingest that leaves what a test tells it to.</summary>
    public ScanKeepTests()
    {
        _base = new ImportTestFactory(_importer);
        _app = _base.WithWebHostBuilder(b => b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db")).ConfigureServices(s =>
        {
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
    public async Task Walk_CollectsAndIsCheckedOnce()
    {
        _ = Pantry.Add("Butter", ShoppingDepartments.Other, new DateOnly(2026, 1, 1));
        Ingest("""{"v":1,"kind":"stock","sure":true,"foods":[]}""",
            """{"v":1,"read":["01.jpg"],"foods":[{"de":"Butter","text":"Butter","amount":"250 g","sure":true},{"de":"Karotte","text":"Karotte","amount":"3","sure":true},{"de":"Quark","text":"Quark","amount":"","sure":false}]}""");
        var id = await ScannedAsync();
        var state = await StateAsync(id);
        Assert.Equal("stock", state.GetProperty("phase").GetString());
        Assert.Equal(["Butter", "Karotte", "Quark"], state.GetProperty("foods").EnumerateArray().Select(static f => f.GetString()));

        var more = await PostPhotoAsync($"/scan/{id}/photos");
        Assert.Equal(HttpStatusCode.OK, more.StatusCode);
        _ = await Jobs.WaitForCompletionAsync(Drafts.StockJob(id)!.Value, CancellationToken.None);

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative)));
        Assert.Matches("value=\"Karotte\"[^>]*checked", page);
        Assert.DoesNotMatch("value=\"Quark\"[^>]*checked", page);
        Assert.DoesNotContain("value=\"Butter\"", page, StringComparison.Ordinal);
        Assert.Contains("1 ist schon eingetragen.", page, StringComparison.Ordinal);

        var answer = await _client.PostFormAsync($"/scan/{id}", $"/scan/{id}/stock", [new("food", "Karotte"), new("food", "Erfunden")]);
        Assert.Equal("/shopping/pantry", answer.Headers.Location?.OriginalString);
        var home = Pantry.All();
        Assert.Equal(["Butter", "Karotte"], home.Select(p => p.Name).Order(StringComparer.Ordinal));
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

        var page = await _client.GetStringAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.Contains("value=\"Reis\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("konnte ich nicht lesen", page, StringComparison.Ordinal);
        Assert.Equal(0, (await StateAsync(id)).GetProperty("unread").GetInt32());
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
        Assert.Equal(first, Drafts.OpenStock());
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
        Assert.Equal(DraftStore.MaxStockPhotos, Drafts.StockPhotos(id));
    }

    [Fact]
    public async Task UnknownScan_IsGone_AndTakesNothing()
    {
        const string id = "0123456789abcdef0123456789abcdef";
        Assert.Equal("gone", (await StateAsync(id)).GetProperty("phase").GetString());
        Assert.Equal("gone", JsonElement.Parse(await (await PostPhotoAsync($"/scan/{id}/photos")).Content.ReadAsStringAsync()).GetProperty("phase").GetString());
    }
}
