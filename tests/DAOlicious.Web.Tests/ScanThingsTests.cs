using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Several things in one upload or one picture (ADR 0095): each becomes a scan of its own.</summary>
public sealed class ScanThingsTests : IDisposable
{
    private const string RecipeAndList =
        """{"v":1,"kind":"recipe","sure":true,"foods":[],"photos":[1,3],"also":[{"kind":"shoppinglist","sure":true,"foods":[],"photos":[2]},{"kind":"food","sure":true,"foods":[{"de":"Apfel","text":"Apfel"}],"photos":[4]}]}""";

    private readonly TestDataDir _dir = new("dao-scan-things-");
    private readonly FakeRecipeImporter _importer = new();
    private readonly ImportTestFactory _base;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    /// <summary>Starts the app with an ingest that answers at once.</summary>
    public ScanThingsTests()
    {
        _base = new ImportTestFactory(_importer);
        _app = _base.WithWebHostBuilder(b => b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db")).ConfigureServices(s =>
        {
            _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            _ = s.RemoveAll<DraftStore>().AddSingleton(new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System));
        }));
        _client = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _base.Dispose();
        _dir.Dispose();
    }

    private DraftStore Drafts => _app.Services.GetRequiredService<DraftStore>();

    private IImportJobScheduler Jobs => _app.Services.GetRequiredService<IImportJobScheduler>();

    private async Task<string> UploadAsync(string scan, int photos, string? after = null)
    {
        _importer.OnExtract = folder =>
        {
            var kind = Path.Combine(folder, "kind.txt");
            var (file, content) = (File.Exists(kind) ? File.ReadAllText(kind) : "") switch
            {
                "scan" => ("scan.json", scan),
                "list" => ("list.json", """{"v":1,"lines":["2 l Milch"],"missed":false}"""),
                _ => ("draft.json", """{"title":"Suppe","ingredients":["1 Karotte"],"instructions":[]}"""),
            };
            File.WriteAllText(Path.Combine(folder, file), content);
        };
        using var token = new StringContent(await _client.TokenAsync(ScanEndpoints.Path));
        using var before = new StringContent(after ?? "");
        using var form = new MultipartFormDataContent { { token, PageForm.TokenField }, { before, ScanEndpoints.AfterParam } };
        // The form disposes of its parts.
        Enumerable.Range(1, photos).Select(Photo).ToList().ForEach(photo => form.Add(photo, "files", "scan.jpg"));

        var address = (await _client.PostAsync(new Uri(ScanEndpoints.Path, UriKind.Relative), form)).Headers.Location!.OriginalString;
        _ = await Jobs.WaitForCompletionAsync(Guid.Parse(address[(address.IndexOf('=', StringComparison.Ordinal) + 1)..]), CancellationToken.None);
        var id = address["/scan/".Length..address.IndexOf('?', StringComparison.Ordinal)];
        foreach (var job in Drafts.ThingsOf(Drafts.ThingsBehind(id)).Append(Drafts.ScanJoined(id) ?? id).Select(t => Drafts.ScanTargetOf(t)?.JobId).OfType<Guid>())
        {
            _ = await Jobs.WaitForCompletionAsync(job, CancellationToken.None);
        }

        return address;
    }

    /// <summary>A photo whose last byte is its number.</summary>
    private static ByteArrayContent Photo(int number) =>
        new([0xFF, 0xD8, 0xFF, 0xE0, (byte)number]) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } };

    private string Beside(string scan) => File.ReadAllText(Path.Combine(Drafts.FolderOf(Drafts.ScanTargetOf(scan)!.DraftId), "beside.txt"));

    private static string IdIn(string address) => address["/scan/".Length..address.IndexOf('?', StringComparison.Ordinal)];

    private byte[] LastBytes(string scan) =>
        [.. Directory.GetFiles(Path.Combine(Drafts.FolderOf(scan), "input")).Order(StringComparer.Ordinal).Select(static f => File.ReadAllBytes(f)[^1])];

    private async Task<string> PageAsync(string address) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(address, UriKind.Relative)));

    [Fact]
    public async Task Upload_OfSeveralThings_GivesEachItsOwnPhotosAndReader()
    {
        var address = await UploadAsync(RecipeAndList, photos: 4);

        var things = Drafts.ThingsOf(IdIn(address));
        Assert.Equal(3, things.Count);
        Assert.Equal([1, 3], LastBytes(things[0]));
        Assert.Equal(["01.jpg", "02.jpg"], Directory.GetFiles(Path.Combine(Drafts.FolderOf(things[0]), "input")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal([2], LastBytes(things[1]));
        Assert.Equal([4], LastBytes(things[2]));
        Assert.Equal(ScanKind.Recipe, Drafts.ScanTargetOf(things[0])!.Kind);
        Assert.NotNull(Drafts.AddedFrom(things[1]));
        Assert.Null(Drafts.ScanTargetOf(things[2]));
        var line = Assert.Single(_app.Services.GetRequiredService<HouseholdRegistry>().Home.ShoppingList.GetAll());
        Assert.Contains("Milch", line.Name, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upload_OfSeveralThings_ListsThem_AndOpensNone()
    {
        var address = await UploadAsync(RecipeAndList, photos: 4);
        var things = Drafts.ThingsOf(IdIn(address));

        var page = await PageAsync(address);
        Assert.Contains("Suppe", page, StringComparison.Ordinal);
        Assert.Contains("Apfel?", page, StringComparison.Ordinal);
        Assert.Contains("action=\"/history/undo\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-autorefresh", page[page.IndexOf("scan-things", StringComparison.Ordinal)..page.IndexOf("</ul>", page.IndexOf("scan-things", StringComparison.Ordinal), StringComparison.Ordinal)], StringComparison.Ordinal);

        // A row leads to the one thing, and from there back to all.
        var own = await _client.GetAsync(new Uri($"/scan/{things[0]}", UriKind.Relative));
        Assert.Equal($"/import/draft/{Drafts.ScanTargetOf(things[0])!.DraftId}", own.Headers.Location?.AbsolutePath);
        Assert.Contains($"/scan/{things[0]}?things=1", await PageAsync(own.Headers.Location!.AbsolutePath), StringComparison.Ordinal);
        Assert.Contains($"/scan/{things[0]}?things=1", await PageAsync($"/scan/{things[2]}"), StringComparison.Ordinal);

        var state = JsonElement.Parse(await _client.GetStringAsync(new Uri($"/scan/{things[0]}/state", UriKind.Relative)));
        Assert.Equal(things.Skip(1), state.GetProperty("things").EnumerateArray().Select(static t => t.GetString()));
    }

    [Fact]
    public async Task Upload_OfSeveralThings_SaysInTheRowWhatIsRead_NotInAMessageToo()
    {
        var address = await UploadAsync(RecipeAndList, photos: 4);
        var recipe = Drafts.ScanTargetOf(Drafts.ThingsOf(IdIn(address))[0])!.DraftId;
        var job = Jobs.Recent(20).Single(j => j.Kind == ImportJobKind.ExtractDraft && j.DraftId == recipe);

        // A phone that showed the reader at work would be told on the next page.
        using var phone = _app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        phone.DefaultRequestHeaders.Add("Cookie", $"dao-adding={job.Id:N}");
        Assert.Contains("data-import-ended", await phone.GetStringAsync(new Uri("/shopping", UriKind.Relative)), StringComparison.Ordinal);
        Assert.DoesNotContain("data-import-ended", await phone.GetStringAsync(new Uri(address, UriKind.RelativeOrAbsolute)), StringComparison.Ordinal);
    }

    /// <summary>The list on the same picture must not end up among the recipe's ingredients, nor the other way round.</summary>
    [Fact]
    public async Task OnePicture_TellsEachReaderWhatElseIsInIt()
    {
        var address = await UploadAsync(
            """{"v":1,"kind":"recipe","sure":true,"foods":[],"photos":[1],"also":[{"kind":"menu","sure":true,"foods":[],"photos":[1]}]}""", photos: 1);

        var things = Drafts.ThingsOf(IdIn(address));
        Assert.Equal("menu", Beside(things[0]));
        Assert.Equal("recipe", Beside(things[1]));
        Assert.Equal([1], LastBytes(things[1]));
    }

    /// <summary>A line of it may belong to the other thing, so the person looks before it is on the list.</summary>
    [Fact]
    public async Task ShoppingList_BesideSomethingElse_WaitsForItsCheckPage()
    {
        var address = await UploadAsync(
            """{"v":1,"kind":"recipe","sure":true,"foods":[],"photos":[1],"also":[{"kind":"shoppinglist","sure":true,"foods":[],"photos":[1]}]}""", photos: 1);

        var list = Drafts.ThingsOf(IdIn(address))[1];
        Assert.Null(Drafts.AddedFrom(list));
        Assert.Empty(_app.Services.GetRequiredService<HouseholdRegistry>().Home.ShoppingList.GetAll());
        var page = await _client.GetAsync(new Uri($"/scan/{list}", UriKind.Relative));
        Assert.StartsWith("/shopping/add/", page.Headers.Location?.AbsolutePath, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FurtherPage_WithSomethingElseOnIt_ListsThatWithTheFirstPage()
    {
        var first = IdIn(await UploadAsync("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""", photos: 1));
        var second = IdIn(await UploadAsync(
            """{"v":1,"kind":"recipe","sure":true,"foods":[],"photos":[1],"continues":true,"also":[{"kind":"menu","sure":true,"foods":[],"photos":[1]}]}""", photos: 1, after: first));

        Assert.Equal(first, Drafts.ScanJoined(second));
        var things = Drafts.ThingsOf(first);
        Assert.Equal(2, things.Count);
        Assert.DoesNotContain(second, things);
        Assert.Equal(first, Drafts.ThingsBehind(things[1]));
        Assert.Equal("menu", Beside(first));
        Assert.Equal(2, LastBytes(first).Length);

        // The open camera still hears of it from the photo it sent.
        var state = JsonElement.Parse(await _client.GetStringAsync(new Uri($"/scan/{second}/state", UriKind.Relative)));
        Assert.Equal([things[1]], state.GetProperty("things").EnumerateArray().Select(static t => t.GetString()));
        var check = await PageAsync($"/import/draft/{Drafts.ScanTargetOf(first)!.DraftId}");
        Assert.Contains($"/scan/{first}?things=1", check, StringComparison.Ordinal);
        Assert.Contains($"/scan?after={first}", check, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Recognising_Again_SplitsNothingTwice_AndNoRowAsksMeanwhile()
    {
        var address = await UploadAsync(RecipeAndList, photos: 4);
        var things = Drafts.ThingsOf(IdIn(address));
        Assert.Equal(ScanPhase.Ask, ScanProgress.Of(things[2], null, Drafts, Jobs).Phase);

        using var go = new ManualResetEventSlim();
        var extract = _importer.OnExtract!;
        _importer.OnExtract = folder =>
        {
            _ = go.Wait(TimeSpan.FromSeconds(20));
            extract(folder);
        };
        var job = Jobs.EnqueueRecognise(things[0]).Id;
        Assert.Equal(ScanPhase.Working, ScanProgress.Of(things[2], null, Drafts, Jobs).Phase);
        Assert.Contains("data-autorefresh=\"1200\"", await PageAsync(ScanEndpoints.ThingsHref(things[0])), StringComparison.Ordinal);
        go.Set();
        _ = await Jobs.WaitForCompletionAsync(job, CancellationToken.None);

        Assert.Equal(things, Drafts.ThingsOf(things[0]));
        Assert.Equal(ScanPhase.Ask, ScanProgress.Of(things[2], null, Drafts, Jobs).Phase);
    }

    [Fact]
    public async Task Upload_OfOneThing_StillOpensByItself()
    {
        var address = await UploadAsync("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""", photos: 3);

        Assert.Empty(Drafts.ThingsOf(IdIn(address)));
        Assert.Equal([1, 2, 3], LastBytes(IdIn(address)));
        var page = await _client.GetAsync(new Uri(address, UriKind.Relative));
        Assert.StartsWith("/import/draft/", page.Headers.Location?.AbsolutePath, StringComparison.Ordinal);
    }
}
