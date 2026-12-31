using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>One entry for anything (ADR 0095): what it leads to, and what it never decides itself.</summary>
public sealed partial class ScanTests : IDisposable
{
    private const string Draft = """{"title":"Suppe","ingredients":["1 Karotte"],"instructions":[]}""";

    private readonly TestDataDir _dir = new("dao-scan-");
    private readonly FakeRecipeImporter _importer = new();
    private readonly ImportTestFactory _base;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    /// <summary>The app with a reader that leaves what a test tells it to.</summary>
    public ScanTests()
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

    /// <summary>The ingest recognises <paramref name="scan"/>; the recipe reader finds a recipe.</summary>
    private void Recognises(string scan, bool readsRecipe = true) => _importer.OnExtract = folder =>
    {
        var kind = Path.Combine(folder, "kind.txt");
        if (File.Exists(kind) && File.ReadAllText(kind) == "scan")
        {
            File.WriteAllText(Path.Combine(folder, "scan.json"), scan);
        }
        else if (readsRecipe && !File.Exists(kind))
        {
            File.WriteAllText(Path.Combine(folder, "draft.json"), Draft);
        }
    };

    private async Task<string> SendPhotoAsync(string fileName = "bild.jpg", string contentType = "image/jpeg")
    {
        using var token = new StringContent(await _client.TokenAsync(ScanEndpoints.Path));
        using var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { token, PageForm.TokenField }, { file, "files", fileName } };
        var answer = await _client.PostAsync(new Uri(ScanEndpoints.Path, UriKind.Relative), form);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return answer.Headers.Location!.OriginalString;
    }

    private async Task<string> SendTextAsync(string text)
    {
        var answer = await _client.PostFormAsync(ScanEndpoints.Path, ScanEndpoints.Path, [new("text", text)]);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return answer.Headers.Location!.OriginalString;
    }

    /// <summary>Sends a photo and waits until it is recognised and read; returns the scan's id.</summary>
    private async Task<string> ScannedAsync()
    {
        var location = await SendPhotoAsync();
        var match = ScanAddress().Match(location);
        Assert.True(match.Success, location);
        var id = match.Groups[1].Value;
        _ = await Jobs.WaitForCompletionAsync(Guid.Parse(match.Groups[2].Value), CancellationToken.None);
        if (Drafts.ScanTargetOf(id) is { } target)
        {
            _ = await Jobs.WaitForCompletionAsync(target.JobId, CancellationToken.None);
        }

        return id;
    }

    private async Task<string> PageAsync(string id, string query = "")
    {
        var answer = await _client.GetAsync(new Uri($"/scan/{id}{query}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("", ScanEndpoints.Words.Empty)]
    [InlineData("2000 0000 0001 5", ScanEndpoints.Words.Barcode)]
    [InlineData("2000000000016", ScanEndpoints.Words.WrongNumber)]
    [InlineData("https://example.com/rezept", ScanEndpoints.Words.Link)]
    [InlineData("Schau mal: https://example.com/rezept!", ScanEndpoints.Words.Link)]
    [InlineData("Petersilie", ScanEndpoints.Words.Name)]
    [InlineData("Suppe\n1 Karotte\nAlles weich kochen.", ScanEndpoints.Words.Text)]
    [InlineData("Zutaten\n1 Karotte\nSalz", ScanEndpoints.Words.Text)]
    [InlineData("Milch\nEier\n500 g Mehl", ScanEndpoints.Words.ShoppingList)]
    [InlineData("Einkaufsliste:\n- [ ] Milch\n- [ ] Eier", ScanEndpoints.Words.ShoppingList)]
    [InlineData("Einkaufsliste:\nMilch", ScanEndpoints.Words.ShoppingList)]
    [InlineData("- [x] Brot\n- [ ] Milch", ScanEndpoints.Words.ShoppingList)]
    [InlineData("- [x] Brot\n- [x] Milch", ScanEndpoints.Words.Text)]
    [InlineData("Milch\nEier 6 Stk.", ScanEndpoints.Words.ShoppingList)]
    [InlineData("Suppe\nMilch", ScanEndpoints.Words.ShoppingList)]
    [InlineData("Suppe\nKochen.", ScanEndpoints.Words.Text)]
    public void Words_AreToldApartWithoutAModel(string text, object kind) => Assert.Equal(kind, ScanEndpoints.Sort(text));

    [Fact]
    public async Task Text_LeadsToTheFeatureThatKnowsIt()
    {
        Assert.StartsWith("/shopping?scan=2000000000015", await SendTextAsync("2000000000015"), StringComparison.Ordinal);
        Assert.Equal("/recipes?q=Petersilie", await SendTextAsync("Petersilie"));
        Assert.Equal("/scan?problem=number", await SendTextAsync("2000000000016"));
        Assert.Equal("/scan?problem=empty", await SendTextAsync("  "));
        Assert.Equal("/scan?problem=link", await SendTextAsync("http://localhost/rezept"));
        Assert.StartsWith("/import?url=", await SendTextAsync("https://www.instagram.com/p/abc/"), StringComparison.Ordinal);
        Assert.StartsWith("/import/status/", await SendTextAsync("Suppe\n1 Karotte\nAlles weich kochen."), StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> AddWordsAsync(string words, string? post = null) =>
        await _client.PostFormAsync("/import", "/import", [new("_handler", "import-form"), new("text", words), new("url", post ?? "")]);

    [Fact]
    public async Task AddPage_ALinkPastedInsteadOfACaption_IsAdded()
    {
        _ = await AddWordsAsync("Lieber das: https://example.com/rezept", "https://www.tiktok.com/v/1");
        var job = Assert.Single(Jobs.Recent(5));
        Assert.Equal(ImportJobKind.Recipe, job.Kind);
        Assert.Equal("https://example.com/rezept", job.Url);
    }

    [Fact]
    public async Task AddPage_ACaptionThatNamesALink_StaysThePosts()
    {
        _ = await AddWordsAsync("Hirse-Pfanne: 150 g Hirse, 2 Pastinaken, etwas Öl. Garen und mischen. Mehr auf https://example.com/ich", "https://www.tiktok.com/v/1");
        var job = Assert.Single(Jobs.Recent(5));
        Assert.Equal(ImportJobKind.ExtractDraft, job.Kind);
        Assert.Equal("https://www.tiktok.com/v/1", Drafts.LinkOf(job.DraftId!));
    }

    [Theory]
    [InlineData("https://example.com/rezept")]
    [InlineData("Suppe\n1 Karotte\nAlles weich kochen.")]
    [InlineData("Suppe von http://localhost/suppe\n1 Karotte, fein gewürfelt\n1 Liter Wasser\nAlles 20 Minuten weich kochen.")]
    public async Task AddPage_TakesALinkOrAWholeText(string words)
    {
        var answer = await AddWordsAsync(words);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        var job = Assert.Single(Jobs.Recent(5));
        Assert.EndsWith(ImportActivity.StatusHref(job.Id), answer.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Petersilie", "noch kein Rezept")]
    [InlineData("2000000000015", "noch kein Rezept")]
    [InlineData("https://kuchen/rezept", "vollständigen Link")]
    [InlineData(" ", "Füge einen Link")]
    public async Task AddPage_SaysWhatIsMissing_AndStartsNothing(string words, string reason)
    {
        var answer = await AddWordsAsync(words);
        Assert.Contains(reason, WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Empty(Jobs.Recent(5));
    }

    [Fact]
    public async Task AddPage_InstagramLinkAlone_AsksForScreenshots()
    {
        var answer = await AddWordsAsync("https://www.instagram.com/p/abc/");
        Assert.Contains("problem=instagram", answer.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Empty(Jobs.Recent(5));
    }

    [Fact]
    public async Task CertainPhoto_GoesToItsReader_AndCanBeReadAsSomethingElse()
    {
        Recognises("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
        var id = await ScannedAsync();

        var target = Drafts.ScanTargetOf(id)!;
        Assert.Equal(ScanKind.Recipe, target.Kind);
        var forward = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.Equal($"/import/draft/{target.DraftId}", forward.Headers.Location?.OriginalString.Replace("http://localhost", "", StringComparison.Ordinal));
        var check = await _client.GetStringAsync(new Uri($"/import/draft/{target.DraftId}", UriKind.Relative));
        Assert.Contains($"/scan/{id}?choose=1", check, StringComparison.Ordinal);

        Assert.Contains("value=\"Menu\"", await PageAsync(id, "?choose=1"), StringComparison.Ordinal);
        var answer = await _client.PostFormAsync($"/scan/{id}?choose=1", $"/scan/{id}", [new("kind", "Menu")]);

        Assert.Equal($"/scan/{id}", answer.Headers.Location?.OriginalString);
        var second = Drafts.ScanTargetOf(id)!;
        _ = await Jobs.WaitForCompletionAsync(second.JobId, CancellationToken.None);
        Assert.Equal(ScanKind.Menu, second.Kind);
        Assert.Contains("read:" + Drafts.FolderOf(second.DraftId), _importer.MenuCalls);
        Assert.False(Directory.Exists(Drafts.FolderOf(target.DraftId)), "the wrong reading must not stay as an open draft");
    }

    /// <summary>A pasted list is checked first; only what stays ticked goes on ours, and only once.</summary>
    [Fact]
    public async Task PastedList_IsChecked_ThenAdded()
    {
        var list = _app.Services.GetRequiredService<HouseholdRegistry>().Home.ShoppingList;
        _ = list.AddOwn("Eier");
        const string pasted = "- Milch\n- eier\n- Mehl";
        var page = await SendTextAsync(pasted);
        Assert.StartsWith("/shopping/add/", page, StringComparison.Ordinal);

        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(page, UriKind.Relative)));
        Assert.Contains("value=\"Milch\"", html, StringComparison.Ordinal);
        Assert.Contains("Steht schon drauf", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split(" checked").Length - 1);

        KeyValuePair<string, string>[] fields = [new("take", "0"), new("name-0", "Hafermilch"), new("name-1", "eier"), new("take", "2"), new("name-2", "Mehl")];
        var token = await _client.TokenAsync(page);
        for (var i = 0; i < 2; i++)
        {
            using var form = new FormUrlEncodedContent([.. fields, new(PageForm.TokenField, token)]);
            var answer = await _client.PostAsync(new Uri(page, UriKind.Relative), form);
            Assert.Equal("/shopping", answer.Headers.Location?.OriginalString);
        }

        Assert.Equal(["Eier", "Hafermilch", "Mehl"], list.GetAll().Select(e => e.Name));
        var entry = Assert.Single(_app.Services.GetRequiredService<HouseholdRegistry>().Home.History.Recent(DateTimeOffset.UtcNow));
        _ = await _client.PostFormAsync(HistoryEndpoints.PagePath, HistoryEndpoints.UndoPath, [new(HistoryEndpoints.IdField, entry.Id)]);
        Assert.Equal(["Eier"], list.GetAll().Select(e => e.Name));
        var asRecipe = await _client.PostFormAsync(ScanEndpoints.Path, ScanEndpoints.Path, [new("text", pasted), new("as", "Recipe")]);
        Assert.StartsWith("/import/status/", asRecipe.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    /// <summary>A list that says so itself is added without a question, with one message that leads there and undoes it.</summary>
    [Fact]
    public async Task PastedListWithATitle_IsAddedAtOnce_AndCanBeUndone()
    {
        var home = _app.Services.GetRequiredService<HouseholdRegistry>().Home;
        _ = home.ShoppingList.AddOwn("Eier");
        var page = await SendTextAsync("Einkaufsliste:\n- [ ] Milch\n- [x] Brot\n- eier\n- Mehl");
        Assert.StartsWith("/scan?added=", page, StringComparison.Ordinal);
        Assert.Equal(["Eier", "Milch", "Mehl"], home.ShoppingList.GetAll().Select(e => e.Name));

        var html = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(page, UriKind.Relative)));
        Assert.Contains("aria-label=\"2 auf der Einkaufsliste\"", html, StringComparison.Ordinal);
        var entry = Assert.Single(home.History.Recent(DateTimeOffset.UtcNow));
        _ = await _client.PostFormAsync(page, "/history/undo", [new("id", entry.Id)]);
        Assert.Equal(["Eier"], home.ShoppingList.GetAll().Select(e => e.Name));
        Assert.DoesNotContain("2 auf der Einkaufsliste", WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(page, UriKind.Relative))), StringComparison.Ordinal);

        // Everything is there already: nothing to say, so the check page explains it.
        _ = home.ShoppingList.AddOwn("Milch");
        Assert.StartsWith("/shopping/add/", await SendTextAsync("Einkaufsliste\nMilch\nEier"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PhotographedList_WithoutDoubt_IsAddedAtOnce()
    {
        _importer.OnExtract = folder =>
        {
            var isScan = File.ReadAllText(Path.Combine(folder, "kind.txt")) == "scan";
            File.WriteAllText(
                Path.Combine(folder, isScan ? "scan.json" : "list.json"),
                isScan ? """{"v":1,"kind":"shoppinglist","sure":true,"foods":[]}""" : """{"v":1,"lines":["2 l Milch","Brot"],"missed":false}""");
        };
        var home = _app.Services.GetRequiredService<HouseholdRegistry>().Home;
        var id = await ScannedAsync();
        Assert.Equal(["2 l Milch", "Brot"], home.ShoppingList.GetAll().Select(e => e.Name));
        var entry = Assert.Single(home.History.Recent(DateTimeOffset.UtcNow));
        var state = await _client.GetStringAsync(new Uri($"/scan/{id}/state", UriKind.Relative));
        Assert.Contains("\"phase\":\"added\"", state, StringComparison.Ordinal);
        Assert.Contains($"\"entry\":\"{entry.Id}\"", state, StringComparison.Ordinal);
        Assert.Contains("\"count\":2", state, StringComparison.Ordinal);
        var forward = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.EndsWith($"/scan?added={entry.Id}", forward.Headers.Location?.OriginalString, StringComparison.Ordinal);

        // It was something else after all: the photo is still there to be read again.
        Assert.Contains("value=\"Recipe\"", await PageAsync(id, "?choose=1"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckedList_StaysUntilItIsAdded_AndIsAddedOnce()
    {
        var id = await Drafts.CreateListAsync("Milch\nEier", ["Milch", "Eier"], CancellationToken.None);

        _ = Assert.Throws<IOException>(() => Drafts.TakeList(id, () => throw new IOException("disk full")));
        Assert.True(Drafts.IsList(id));

        var added = 0;
        _ = Parallel.For(0, 4, _ => Drafts.TakeList(id, () => added++));
        Assert.Equal(1, added);
        Assert.False(Drafts.IsList(id));
    }

    [Theory]
    [InlineData("250 g Butter", "Butter")]
    [InlineData("Butter 250 g", "Butter")]
    [InlineData("Butter, 250g", "Butter")]
    [InlineData("Butter (250 g)", "Butter")]
    [InlineData("Butter 2 Stk.", "Butter")]
    [InlineData("Butter 2 Pckg.", "Butter")]
    [InlineData("Butter 2 x 250 g", "Butter")]
    [InlineData("Saure Sahne 2 Becher", "Saure Sahne")]
    [InlineData("Mehl 550", "Mehl 550")]
    [InlineData("Omega 3 Kapseln", "Omega 3 Kapseln")]
    [InlineData("Rahm 35 %", "Rahm 35 %")]
    [InlineData("2 Stk.", "2 Stk.")]
    public void SameThingToBuy_WhateverItsAmount(string item, string food) =>
        Assert.Equal(ShoppingList.KeyOf(food), ListText.FoodKey(item));

    [Theory]
    [InlineData("Einkaufstaschen", true)]
    [InlineData("Einkaufswagenchip", true)]
    [InlineData("Shopping bags", true)]
    [InlineData("Einkauf", false)]
    [InlineData("Einkaufsliste Migros:", false)]
    [InlineData("Einkaufszettel", false)]
    [InlineData("Einkauf Samstag", false)]
    [InlineData("Einkaufen für Ostern", false)]
    [InlineData("Shopping list", false)]
    [InlineData("Lista de la compra", false)]
    public void FirstLine_IsLeftOut_OnlyWhenItIsATitle(string first, bool isItem) =>
        Assert.Equal(isItem ? 3 : 2, ListText.Items(first + "\nMilch\nEier").Count);

    [Fact]
    public async Task PhotographedList_LeadsToItsCheck_OnlyWithTheShoppingList()
    {
        _importer.OnExtract = folder =>
        {
            var isScan = File.ReadAllText(Path.Combine(folder, "kind.txt")) == "scan";
            File.WriteAllText(
                Path.Combine(folder, isScan ? "scan.json" : "list.json"),
                isScan ? """{"v":1,"kind":"shoppinglist","sure":true,"foods":[]}""" : """{"v":1,"lines":["2 l Milch"],"missed":true}""");
        };
        var id = await ScannedAsync();
        var target = Drafts.ScanTargetOf(id)!;
        var forward = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.EndsWith($"/shopping/add/{target.DraftId}", forward.Headers.Location?.OriginalString, StringComparison.Ordinal);
        var check = await _client.GetStringAsync(new Uri($"/shopping/add/{target.DraftId}", UriKind.Relative));
        Assert.Contains("2 l Milch", check, StringComparison.Ordinal);
        Assert.Contains("nicht lesbar", check, StringComparison.Ordinal);

        _app.Services.GetRequiredService<HouseholdRegistry>().Home.Areas.Save(FeatureAreaChoice.AllOn with { Off = [nameof(FeatureArea.Shopping)] });
        Assert.DoesNotContain("value=\"ShoppingList\"", await PageAsync(await ScannedAsync()), StringComparison.Ordinal);
        Assert.DoesNotContain("Einkaufsliste", await KindsAsync());
        Assert.StartsWith("/import/status/", await SendTextAsync("Milch\nEier"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhileReading_ThePageShowsThePhoto_AndWhatWasReadSoFar()
    {
        using var reading = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        _importer.OnExtract = folder =>
        {
            if (File.Exists(Path.Combine(folder, "kind.txt")))
            {
                File.WriteAllText(Path.Combine(folder, "scan.json"), """{"v":1,"kind":"recipe","sure":true,"foods":[]}""");
                return;
            }

            File.WriteAllText(Path.Combine(folder, "found.json"), """{"v":1,"title":"Linsen <b>","items":["200 g Linsen"]}""");
            reading.Set();
            _ = goOn.Wait(TimeSpan.FromSeconds(20));
            File.WriteAllText(Path.Combine(folder, "draft.json"), Draft);
        };
        var id = ScanAddress().Match(await SendPhotoAsync()).Groups[1].Value;
        try
        {
            Assert.True(reading.Wait(TimeSpan.FromSeconds(20)));
            using var answer = await _client.GetAsync(new Uri(ScanEndpoints.PageHref(id), UriKind.Relative));
            var html = await answer.Content.ReadAsStringAsync();
            Assert.Contains("Linsen &lt;b&gt;", html, StringComparison.Ordinal);
            Assert.Contains("<li>200 g Linsen</li>", html, StringComparison.Ordinal);
            Assert.Contains($"src=\"{ScanEndpoints.PhotoHref(id)}\"", html, StringComparison.Ordinal);
        }
        finally
        {
            goOn.Set();
        }

        _ = await Jobs.WaitForCompletionAsync(Drafts.ScanTargetOf(id)!.JobId, CancellationToken.None);
        Assert.StartsWith("/import/draft/", await ForwardAsync(id), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Photo_IsServedOnlyForAScan()
    {
        Recognises("""{"v":1,"kind":"other","sure":false,"foods":[]}""");
        var id = await ScannedAsync();
        using var photo = await _client.GetAsync(new Uri(ScanEndpoints.PhotoHref(id), UriKind.Relative));
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
        Assert.True(photo.Headers.CacheControl?.Private);

        var draft = await Drafts.CreateAsync([new DraftFile("a.jpg", "image/jpeg", new MemoryStream([1]))], null, null, CancellationToken.None);
        foreach (var other in new[] { draft, "nope" })
        {
            using var none = await _client.GetAsync(new Uri(ScanEndpoints.PhotoHref(other), UriKind.Relative));
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        }
    }

    [Fact]
    public async Task UncertainPhoto_IsAsked_AndNotRead()
    {
        Recognises("""{"v":1,"kind":"menu","sure":false,"foods":[]}""");
        var id = await ScannedAsync();

        Assert.Null(Drafts.ScanTargetOf(id));
        Assert.Empty(_importer.MenuCalls);
        var page = await PageAsync(id);
        Assert.Contains("Was ist es?", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Recipe\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Menu\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Meal\"", page, StringComparison.Ordinal);
    }

    /// <summary>Look-alikes differ in what they do: also a certain food is only proposed, without any verdict.</summary>
    [Fact]
    public async Task PlainFood_IsProposed_NeverOpened()
    {
        Recognises("""{"v":1,"kind":"food","sure":true,"foods":[{"de":"Petersilie","text":"Petersilie"},{"de":"Koriander","text":"Koriander"}]}""");
        var page = await PageAsync(await ScannedAsync());

        Assert.Contains("/recipes?q=Petersilie", page, StringComparison.Ordinal);
        Assert.Contains("/recipes?q=Koriander", page, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"verdict", page, StringComparison.Ordinal);
    }

    /// <summary>The ingest recognises <paramref name="kind"/> and its reader leaves <paramref name="read"/> in <paramref name="file"/>.</summary>
    private void Reads(string kind, string file, string read) => _importer.OnExtract = folder =>
    {
        var isScan = File.ReadAllText(Path.Combine(folder, "kind.txt")) == "scan";
        File.WriteAllText(
            Path.Combine(folder, isScan ? "scan.json" : file),
            isScan ? $$"""{"v":1,"kind":"{{kind}}","sure":true,"foods":[]}""" : read);
    };

    private async Task<string> ForwardAsync(string id)
    {
        var answer = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return answer.Headers.Location!.OriginalString.Replace("http://localhost", "", StringComparison.Ordinal);
    }

    /// <summary>The list is checked by the person before anything is rated, like behind a barcode.</summary>
    [Fact]
    public async Task PackageWithoutBarcode_LeadsToTheCheckOfItsList()
    {
        Reads("package", "label.json", """{"name":"Linsensuppe","brand":"","quantity":"","serving":"","ingredients":"Wasser, Linsen","traces":[]}""");
        var id = await ScannedAsync();
        var label = Drafts.ScanTargetOf(id)!.DraftId;
        var code = Drafts.LabelBarcodeOf(label);
        Assert.True(Gtin.IsOwn(code));

        var check = await ForwardAsync(id);
        Assert.Equal($"/shopping?scan={code}&label={label}", check);
        var sheet = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(check, UriKind.Relative)));
        Assert.Contains("Wasser, Linsen", sheet, StringComparison.Ordinal);
        Assert.Contains($"/scan/{id}?choose=1", sheet, StringComparison.Ordinal);

        var saved = await _client.PostFormAsync(check, "/shopping/label/save", [new("id", label), new("name", "Linsensuppe"), new("ingredients", "Wasser, Linsen")]);
        var waiting = await _client.GetStringAsync(saved.Headers.Location);
        Assert.DoesNotContain($">{code}<", waiting, StringComparison.Ordinal);
        Assert.Contains(code, _app.Services.GetRequiredService<HouseholdRegistry>().Home.Checked.Newest());
    }

    [Fact]
    public async Task PackageWithoutItsList_AsksForBarcodeOrList()
    {
        Reads("package", "label.json", """{"name":"Linsensuppe","ingredients":"","traces":[]}""");
        var id = await ScannedAsync();
        var page = await PageAsync(id);
        var label = Drafts.ScanTargetOf(id)!.DraftId;
        var typing = $"/shopping?scan={Drafts.LabelBarcodeOf(label)}&label={label}";

        Assert.Contains("Strichcode oder die deutsche Zutatenliste", page, StringComparison.Ordinal);
        Assert.Contains($"href=\"{typing}\"", page, StringComparison.Ordinal);
        var sheet = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(typing, UriKind.Relative)));
        Assert.Contains("id=\"label-list\"", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("Das konnte ich nicht lesen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Receipt_GoesToTheReceiptCheck()
    {
        _ = _app.Services.GetRequiredService<HouseholdRegistry>().Home.ShoppingList.AddOwn("Milch");
        Reads("receipt", "receipt.json", """{"text":"Milch 1.40\\nBrot 3.20\\nTotal 4.60","source":"claude"}""");
        var id = await ScannedAsync();
        var check = await ForwardAsync(id);

        Assert.Equal($"/shopping/receipt?file={Drafts.ScanTargetOf(id)!.DraftId}", check);
        var page = await _client.GetStringAsync(new Uri(check, UriKind.Relative));
        Assert.Contains("receipt-check__row", page, StringComparison.Ordinal);
        Assert.Contains($"/scan/{id}?choose=1", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreadablePhoto_SaysSo_AndKeepsThePhotoForAnotherTry()
    {
        Recognises("""{"v":1,"kind":"recipe","sure":true,"foods":[]}""", readsRecipe: false);
        var id = await ScannedAsync();

        var page = await PageAsync(id);
        Assert.Contains("Das konnte ich nicht lesen", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Recipe\"", page, StringComparison.Ordinal);
        Assert.True(Drafts.CanRead(id, ScanKind.Menu));
        _ = Assert.Single(Directory.GetFiles(Path.Combine(Drafts.FolderOf(id), "input")));
    }

    [Fact]
    public async Task WrongFile_AndUnknownScan_AreExplained()
    {
        Assert.Equal("/scan?problem=type", await SendPhotoAsync("notizen.zip", "application/zip"));
        Assert.Contains("Foto nicht mehr da", await PageAsync("0123456789abcdef0123456789abcdef"), StringComparison.Ordinal);
        Assert.Contains("Foto nicht mehr da", await PageAsync("nonsense"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scans_AreCappedPerDay_AndGoneAfterOne()
    {
        var time = new ManualTimeProvider();
        var drafts = new DraftStore(Path.Combine(_dir, "capped"), time);
        var id = (await ScanAsync(drafts))!;
        Directory.SetLastWriteTimeUtc(drafts.FolderOf(id), time.GetUtcNow().UtcDateTime);
        Assert.True(drafts.IsScan(id));
        Assert.False(drafts.CanRead(id, ScanKind.Meal), "nobody's diary");
        for (var i = 1; i < DraftStore.MaxScansPerDay; i++)
        {
            Assert.NotNull(await ScanAsync(drafts));
        }

        Assert.Null(await ScanAsync(drafts));
        time.Advance(DraftStore.ScanLifetime + TimeSpan.FromMinutes(1));
        Assert.False(drafts.IsScan(id));
        _ = drafts.CreateBlank();
        Assert.False(Directory.Exists(drafts.FolderOf(id)));
    }

    /// <summary>The photo goes on time in every household, also when nobody there starts another draft.</summary>
    [Fact]
    public async Task Cleanup_DeletesExpiredScans_InEveryHousehold()
    {
        var time = new ManualTimeProvider();
        HouseholdStores Stores(string id, string folder)
        {
            return new(id, new HouseholdFolder(Directory.CreateDirectory(Path.Combine(_dir, folder)).FullName), time);
        }

        var index = new HouseholdIndex(Directory.CreateDirectory(Path.Combine(_dir, "all")).FullName, time);
        var further = index.Create("Weitere");
        var registry = new HouseholdRegistry(Stores(HouseholdRegistry.HomeId, "all"), index, (entry, dir) =>
            new HouseholdStores(entry.Id, new HouseholdFolder(dir), time));
        registry.UseDemo(Stores(HouseholdRegistry.DemoId, "demo"));
        DraftStore[] all = [registry.Home.Drafts, registry.Find(further.Id)!.Drafts, registry.Demo!.Drafts];
        var scans = new List<string>();
        var drafts = new List<string>();
        foreach (var store in all)
        {
            scans.Add(store.FolderOf((await ScanAsync(store))!));
            drafts.Add(store.FolderOf(store.CreateBlank()));
        }

        foreach (var folder in scans.Concat(drafts))
        {
            Directory.SetLastWriteTimeUtc(folder, time.GetUtcNow().UtcDateTime);
        }

        using var cleanup = new DraftCleanup(registry, time, NullLogger<DraftCleanup>.Instance);
        cleanup.RunOnce();
        Assert.All(scans, f => Assert.True(Directory.Exists(f)));

        time.Advance(DraftStore.ScanLifetime + TimeSpan.FromMinutes(1));
        cleanup.RunOnce();
        Assert.All(scans, f => Assert.False(Directory.Exists(f)));
        Assert.All(drafts, f => Assert.True(Directory.Exists(f)));

        time.Advance(DraftStore.Lifetime);
        cleanup.RunOnce();
        Assert.All(drafts, f => Assert.False(Directory.Exists(f)));
    }

    /// <summary>The running app does it by itself: a photo left from before the start is gone soon after.</summary>
    [Fact]
    public async Task App_DeletesExpiredScans_AtItsStart()
    {
        var data = Directory.CreateDirectory(Path.Combine(_dir, "earlier")).FullName;
        var root = Path.Combine(data, HouseholdStores.DraftsFolderName);
        var before = new DraftStore(root, TimeProvider.System);
        var folder = before.FolderOf((await ScanAsync(before))!);
        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow - DraftStore.ScanLifetime - TimeSpan.FromHours(1));

        await using var app = _base.WithWebHostBuilder(b => b.UseSetting("Daolicious:DbPath", Path.Combine(data, "recipes.db")));
        _ = app.Services;
        for (var i = 0; i < 100 && Directory.Exists(folder); i++)
        {
            await Task.Delay(100);
        }

        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task SortingAgain_CountsAgainstTheCap()
    {
        Recognises("""{"v":1,"kind":"recipe","sure":false,"foods":[]}""");
        var id = await ScannedAsync();
        while (Drafts.CountRescan())
        {
            // Use up the day.
        }

        var answer = await _client.PostFormAsync($"/scan/{id}", $"/scan/{id}", [new("kind", "Menu")]);
        Assert.Equal("/scan?problem=limit", answer.Headers.Location?.OriginalString);
        Assert.Empty(_importer.MenuCalls);
    }

    [Fact]
    public async Task WithoutTheDiary_ThePageSaysWhyADishIsMissing()
    {
        Assert.Equal(["Produkt", "Rezept", "Speisekarte", "Gericht", "Zutat", "Einkaufsliste", "Kassenzettel", "Vorräte"], await KindsAsync());
        var areas = _app.Services.GetRequiredService<HouseholdRegistry>().Home.Areas;
        areas.ShowEverything();
        areas.Save(FeatureAreaChoice.AllOn with { Off = [nameof(FeatureArea.Diary)] });
        Recognises("""{"v":1,"kind":"meal","sure":true,"foods":[]}""");
        var page = await PageAsync(await ScannedAsync());

        Assert.DoesNotContain("value=\"Meal\"", page, StringComparison.Ordinal);
        Assert.Contains("Gerichte brauchen das Tagebuch.", page, StringComparison.Ordinal);
        Assert.Contains("href=\"/profile/areas\"", page, StringComparison.Ordinal);
        Assert.Equal(["Produkt", "Rezept", "Speisekarte", "Zutat", "Einkaufsliste", "Kassenzettel", "Vorräte"], await KindsAsync());
    }

    /// <summary>What the camera page shows as signs of what can be scanned.</summary>
    private async Task<IReadOnlyList<string>> KindsAsync() =>
        [.. KindSign.Matches(await EntryAsync()).Select(static m => m.Groups[1].Value)];

    [GeneratedRegex("<li title=\"([^\"]+)\">")]
    private static partial Regex KindSign { get; }

    private async Task<string> EntryAsync() =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ScanEndpoints.Path, UriKind.Relative)));

    private static async Task<string?> ScanAsync(DraftStore drafts)
    {
        await using var photo = new MemoryStream([1, 2, 3]);
        return await drafts.CreateScanAsync([new DraftFile("a.jpg", "image/jpeg", photo)], new ScanFor(PersonId: null, "de", ShopsHere: true), after: null, CancellationToken.None);
    }

    /// <summary>The kinds the ingest may answer with are the names of <see cref="ScanKind"/> (recognise.py).</summary>
    [Fact]
    public void Ingest_AnswersWithTheKindsOfTheApp()
    {
        var python = File.ReadAllText(Path.Combine(DataFilesTests.RepoRoot(), "ingest", "daolicious_ingest", "recognise.py"));
        var from = python.IndexOf("KINDS = {", StringComparison.Ordinal);
        var kinds = python[from..python.IndexOf("\n}", from, StringComparison.Ordinal)].Split('\n').Skip(1).Select(l => l.Split('"')[1]);

        Assert.Equal(Enum.GetNames<ScanKind>().Order(StringComparer.OrdinalIgnoreCase), kinds.Order(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
    }

    [GeneratedRegex("^/scan/([0-9a-f]{32})\\?job=([0-9a-f-]{36})$")]
    private static partial Regex ScanAddress();
}
