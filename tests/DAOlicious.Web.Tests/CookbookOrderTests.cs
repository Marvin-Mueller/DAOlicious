using System.Net;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Cookbooks;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The way to a bound book (docs/features/printed-cookbook.md, "Ordering").</summary>
public sealed class CookbookOrderTests : IDisposable
{
    private const string Working = "Euer Buch wird gestaltet";
    private const string Private = "Die Druckerei sieht alles im Buch";
    private const string OrderPath = "/cookbook/order";
    private static readonly Uri Order = new(OrderPath, UriKind.Relative);

    private readonly TestDataDir _dir = new("dao-cookbook-order-");
    private readonly FakeRecipeImporter _importer = new();
    private readonly List<string> _sheets = [];
    private readonly WebApplicationFactory<Program> _app = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public CookbookOrderTests()
    {
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        var query = new FakeRecipeQuery();
        query.Items.Add(new RecipeListItem("suppe", "Rahmsuppe", "manual", Verdict.Yellow, false, []));
        query.Setup("suppe", new RecipeDetail(
            "suppe", "Rahmsuppe", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High", new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne")],
            ["Suppe kochen."]));
        var extras = new RecipeExtrasStore(Path.Combine(_dir, "recipe-extras.json"));
        extras.SetFavorite("suppe", true);
        extras.SetNote("suppe", "Luca bekommt Bauchweh.");
        _importer.OnExtract = folder => LayOut(folder, 32);
        _factory = _app.WithWebHostBuilder(b =>
        {
            _ = b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db")).UseSetting("Daolicious:ProfilesPath", people.FilePath);
            _ = b.ConfigureServices(s =>
            {
                _ = s.RemoveAll<IRecipeQuery>().AddSingleton<IRecipeQuery>(query);
                _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(_importer);
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _app.Dispose();
        _dir.Dispose();
    }

    private void LayOut(string folder, int pages, int skipped = 0)
    {
        lock (_sheets)
        {
            _sheets.Add(File.ReadAllText(Path.Combine(folder, "sheets.json")));
        }

        File.WriteAllText(Path.Combine(folder, "book.pdf"), "%PDF-1.7");
        File.WriteAllText(Path.Combine(folder, "pages.json"), $$"""{"v":1,"pages":{{pages}},"skipped":{{skipped}}}""");
    }

    private async Task MakeAsync()
    {
        using var answer = await _client.PostFormAsync("/cookbook", CookbookEndpoints.PdfPath, []);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(OrderPath, answer.Headers.Location?.OriginalString);
    }

    private async Task GiftAsync()
    {
        using var answer = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, [KeyValuePair.Create("purpose", CookbookEndpoints.Gift)]);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
    }

    private async Task<string> PageAsync() => WebUtility.HtmlDecode(await _client.GetStringAsync(Order));

    private async Task<string> FinishedAsync()
    {
        for (var i = 0; ; i++)
        {
            var page = await PageAsync();
            if (i == 300 || !page.Contains(Working, StringComparison.Ordinal))
            {
                return page;
            }

            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task ForUs_WarnsThatThePrinterReadsIt_AndHandsOutThePdf()
    {
        await MakeAsync();
        var page = await FinishedAsync();

        Assert.Contains(Private, page, StringComparison.Ordinal);
        Assert.Contains("<dd>32</dd>", page, StringComparison.Ordinal);
        using var pdf = await _client.GetAsync(new Uri(CookbookEndpoints.PdfPath, UriKind.Relative));
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Unser Kochbuch.pdf", pdf.Content.Headers.ContentDisposition?.FileNameStar);
        using var sheets = JsonDocument.Parse(Assert.Single(_sheets));
        var html = string.Concat(sheets.RootElement.GetProperty("sheets").EnumerateArray().Select(e => WebUtility.HtmlDecode(e.GetString())));
        Assert.Contains("Bauchweh", html, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne", html, StringComparison.Ordinal);
        Assert.All(sheets.RootElement.GetProperty("files").EnumerateObject(), f => Assert.True(File.Exists(f.Value.GetString())));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "Ein Foto fehlt im Buch")]
    [InlineData(3, "3 Fotos fehlen im Buch")]
    public async Task PhotosThatCouldNotBePrinted_AreNamedBeforeTheDownload(int skipped, string? said)
    {
        _importer.OnExtract = folder => LayOut(folder, 32, skipped);
        await MakeAsync();
        var page = await FinishedAsync();

        Assert.Equal(said is not null, page.Contains("sich nicht drucken", StringComparison.Ordinal));
        if (said is not null)
        {
            Assert.InRange(page.IndexOf(said, StringComparison.Ordinal), 0, page.IndexOf("PDF laden", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Gift_PrintsNothingAboutTheHousehold_AndNeedsNoWarning()
    {
        await GiftAsync();
        await MakeAsync();
        var page = await FinishedAsync();

        Assert.DoesNotContain(Private, page, StringComparison.Ordinal);
        var sheets = Assert.Single(_sheets);
        Assert.Contains("Rahmsuppe", sheets, StringComparison.Ordinal);
        Assert.DoesNotContain("Bauchweh", sheets, StringComparison.Ordinal);
        Assert.DoesNotContain("Laktosefreie", sheets, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheWarning_BelongsToTheFinishedPdf_NotToTheChoiceMadeSince()
    {
        await MakeAsync();
        _ = await FinishedAsync();
        await GiftAsync();

        Assert.Contains(Private, await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARenamedBook_KeepsTheNamePrintedInThePdf()
    {
        await MakeAsync();
        _ = await FinishedAsync();
        using var renamed = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, [KeyValuePair.Create("title", "Winterküche")]);
        Assert.Equal(HttpStatusCode.Redirect, renamed.StatusCode);

        Assert.Contains("cookbook-bound__title\">Unser Kochbuch<", await PageAsync(), StringComparison.Ordinal);
        using var old = await _client.GetAsync(new Uri(CookbookEndpoints.PdfPath, UriKind.Relative));
        Assert.Equal("Unser Kochbuch.pdf", old.Content.Headers.ContentDisposition?.FileNameStar);

        await MakeAsync();
        Assert.Contains("cookbook-bound__title\">Winterküche<", await FinishedAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("de-CH", "h3")]
    [InlineData("de", "h4")]
    public async Task PrinterNames_FollowTheHeadingAboveThem(string accept, string heading)
    {
        await MakeAsync();
        _ = await FinishedAsync();
        _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(accept);

        Assert.Contains($"<{heading} class=\"cookbook-printers__name\">epubli</{heading}>", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhileItIsMade_ASecondTapWaits_ButTheGiftReplacesIt()
    {
        using var go = new ManualResetEventSlim();
        _importer.OnExtract = folder =>
        {
            _ = go.Wait(TimeSpan.FromSeconds(30));
            if (Directory.Exists(folder))
            {
                LayOut(folder, 16);
            }
        };
        await MakeAsync();
        await MakeAsync();
        Assert.Contains(Working, await PageAsync(), StringComparison.Ordinal);
        await GiftAsync();
        await MakeAsync();
        go.Set();
        var page = await FinishedAsync();

        Assert.DoesNotContain(Private, page, StringComparison.Ordinal);
        Assert.Contains("<dd>16</dd>", page, StringComparison.Ordinal);
        Assert.Equal(2, _importer.DraftCalls.Count);
        Assert.DoesNotContain("Bauchweh", Assert.Single(_sheets), StringComparison.Ordinal);
        Assert.False(Directory.Exists(_importer.DraftCalls[0]));
    }

    [Fact]
    public async Task AFinishedBook_IsKept_UntilSomethingInItChanges()
    {
        await MakeAsync();
        _ = await FinishedAsync();
        await MakeAsync();
        Assert.Contains("cookbook-printer", await PageAsync(), StringComparison.Ordinal);
        _ = Assert.Single(_importer.DraftCalls);

        await GiftAsync();
        await MakeAsync();
        _ = await FinishedAsync();
        Assert.Equal(2, _importer.DraftCalls.Count);
    }

    [Fact]
    public async Task OrdersAtTheSameTime_MakeOneBook()
    {
        // The first answer sets the form cookie that all of them send back.
        _ = await PageAsync();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => MakeAsync()));
        Assert.Contains("cookbook-printer", await FinishedAsync(), StringComparison.Ordinal);
        _ = Assert.Single(_importer.DraftCalls);
    }

    [Fact]
    public async Task ABookThatFailed_SaysSo_AndCanBeTriedAgain()
    {
        _importer.OnExtract = null;
        await MakeAsync();
        var page = await FinishedAsync();

        Assert.Contains("Das hat nicht geklappt", page, StringComparison.Ordinal);
        Assert.Contains("Neu gestalten", page, StringComparison.Ordinal);
        Assert.DoesNotContain("cookbook-printer", page, StringComparison.Ordinal);
        await MakeAsync();
        _ = await FinishedAsync();
        Assert.Equal(2, _importer.DraftCalls.Count);
        using var none = await _client.GetAsync(new Uri(CookbookEndpoints.PdfPath, UriKind.Relative));
        Assert.Equal(OrderPath, none.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("de", "de-CH,de;q=0.9", 40, "CH: Bookfactory, epubli")]
    [InlineData("gsw-zh", null, 40, "CH: Bookfactory, epubli")]
    [InlineData("de", "de-DE,de;q=0.9", 40, "DE: epubli, viaprinto")]
    [InlineData("en", "en-GB, de-CH;q=0.5", 40, "CH: Bookfactory, epubli")]
    [InlineData("de", "de", 40, "CH: Bookfactory, epubli | DE: epubli, viaprinto")]
    [InlineData("de", "de-DE", 16, "DE: epubli")]
    [InlineData("de", "de-CH", 500, "CH: epubli")]
    public void Printers_AreThoseOfTheCountry_ThatBindSoManyPages(string language, string? accept, int pages, string expected)
    {
        var request = new DefaultHttpContext().Request;
        request.Headers.AcceptLanguage = accept;

        var shown = BookPrinters.For(UiLanguage.All.Single(l => l.Code == language), request.GetTypedHeaders(), pages);

        Assert.Equal(expected, string.Join(" | ", shown.Select(c =>
            $"{(c.Country.Key.EndsWith("Switzerland", StringComparison.Ordinal) ? "CH" : "DE")}: {string.Join(", ", c.Printers.Select(p => p.Name))}")));
    }
}
