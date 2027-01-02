using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Receipts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Export slips on paper that are scanned, and those in the customs app.</summary>
public sealed class PaperSlipTests : IDisposable
{
    private static readonly Market Lidl = new("node/1", "lidl", "Lidl Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Edeka = new("node/2", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/3", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-paper-slip-").FullName;
    private readonly ShoppingListStore _list;
    private readonly FakeRecipeImporter _importer = new();
    private readonly BorderFactory _base;
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public PaperSlipTests()
    {
        var favourites = Path.Combine(_dir, MarketStore.FavouritesFileName);
        File.WriteAllText(favourites, System.Text.Json.JsonSerializer.Serialize(new[] { Lidl, Edeka, Swiss, Swiss with { Id = "node/4" } }, System.Text.Json.JsonSerializerOptions.Web));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _base = new BorderFactory(_dir, _list, new MarketStore(Path.Combine(_dir, MarketStore.FileName), favourites), new BorderTripStore(new HouseholdFolder(_dir)));
        _app = _base.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(_importer);
            _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            _ = s.RemoveAll<DraftStore>().AddSingleton(new DraftStore(Path.Combine(_dir, "drafts"), TimeProvider.System));
        }));
        _client = _app.CreateClient();
        _ = _list.AddOwn("Milch");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _base.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private HouseholdStores Home => _app.Services.GetRequiredService<HouseholdRegistry>().Home;

    private DraftStore Drafts => _app.Services.GetRequiredService<DraftStore>();

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private ExportSlip Add(Market shop, decimal total, int daysAgo = 1) =>
        Home.ExportSlips.Add(ExportSlip.Of(shop, Today.AddDays(-daysAgo), total, "CH")!);

    private ExportSlip Saved(string id) => Home.ExportSlips.All().Single(s => s.Id == id);

    private static string Paper(string shop, int daysAgo, string total) =>
        $"{shop}\n{Today.AddDays(-daysAgo).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}\nTotal {total}";

    /// <summary>Scans a photo the ingest reads as that form; returns the page the person ends on.</summary>
    private async Task<(Uri Address, string Page, string Scan)> ScanAsync(string text, string slip)
    {
        _importer.OnExtract = folder =>
        {
            var isScan = File.ReadAllText(Path.Combine(folder, "kind.txt")).Trim() == "scan";
            File.WriteAllText(
                Path.Combine(folder, isScan ? "scan.json" : "receipt.json"),
                isScan ? """{"v":1,"kind":"receipt","sure":true,"foods":[]}""" : System.Text.Json.JsonSerializer.Serialize(new { text, source = "claude", slip }));
        };
        using var token = new StringContent(await _client.TokenAsync(ScanEndpoints.Path));
        using var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { token, PageForm.TokenField }, { file, "files", "scan.jpg" } };
        using var sent = await _client.PostAsync(new Uri(ScanEndpoints.Path, UriKind.Relative), form);
        var id = Directory.GetDirectories(Path.Combine(_dir, "drafts")).Select(Path.GetFileName).Single(Drafts.IsScan)!;
        var jobs = _app.Services.GetRequiredService<IImportJobScheduler>();
        foreach (var job in jobs.Recent(int.MaxValue).Reverse().ToList())
        {
            _ = await jobs.WaitForCompletionAsync(job.Id, CancellationToken.None);
        }

        _ = await jobs.WaitForCompletionAsync(Drafts.ScanTargetOf(id)!.JobId, CancellationToken.None);
        using var page = await _client.GetAsync(new Uri($"/scan/{id}", UriKind.Relative));
        return (page.RequestMessage!.RequestUri!, WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync()), id);
    }

    [Fact]
    public async Task AStampedForm_MarksItsSlip_AndTheHistoryTakesItBack()
    {
        var (slip, other) = (Add(Edeka, 62.35m), Add(Lidl, 80m));
        var (address, page, _) = await ScanAsync(Paper("EDEKA Demo", 1, "62,35"), "stamped");

        Assert.Contains("added=", address.Query, StringComparison.Ordinal);
        Assert.Contains("Ausfuhrschein abgestempelt: Edeka Demo", page, StringComparison.Ordinal);
        Assert.True(Saved(slip.Id).Waits);
        Assert.False(Saved(other.Id).Waits);

        var entry = Assert.Single(Home.History.Recent(DateTimeOffset.UtcNow), e => e.Source == HistorySource.Slip);
        using var undo = await _client.PostFormAsync(ShoppingEndpoints.PagePath, HistoryEndpoints.UndoPath, [new("id", entry.Id)]);
        Assert.Null(Saved(slip.Id).StampedAt);
    }

    [Theory]
    [InlineData("open", "62,35")]
    [InlineData("unsure", "62,35")]
    [InlineData("stamped", "62,38")] // the amount was read wrong: same shop and day, the person looks
    public async Task WhenItIsNotCertain_ThePageShowsTheSlipWithItsSteps(string stamp, string total)
    {
        var slip = Add(Edeka, 62.35m);
        var (address, page, _) = await ScanAsync(Paper("Edeka", 1, total), stamp);

        Assert.Equal(ReceiptCheck.PagePath, address.AbsolutePath);
        Assert.Contains("data-testid=\"paper-slips\"", page, StringComparison.Ordinal);
        Assert.Contains(slip.Id, page, StringComparison.Ordinal);
        Assert.Null(Saved(slip.Id).StampedAt);
    }

    [Theory]
    [InlineData("stamped", true)]
    [InlineData("open", false)]
    public async Task AFormOfAnUnknownPurchase_IsSavedWithOneTap(string stamp, bool stamped)
    {
        _list.RemoveOwn("Milch");
        var (address, page, _) = await ScanAsync(Paper("Edeka", 2, "71,20"), stamp);
        Assert.Equal(stamped, page.Contains($"name=\"{SlipEndpoints.StampedField}\" value=\"1\" checked", StringComparison.Ordinal));
        Assert.Contains("name=\"total\" value=\"71.20\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"price\"", page, StringComparison.Ordinal);

        List<KeyValuePair<string, string>> fields =
            [new(ReceiptCheck.Marker, "1"), new("market", Edeka.Id), new("date", Today.AddDays(-2).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "71.20")];
        if (stamped)
        {
            fields.Add(new(SlipEndpoints.StampedField, "1"));
        }

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, [.. fields]);
        var after = WebUtility.HtmlDecode(await saved.Content.ReadAsStringAsync());
        Assert.Contains("data-testid=\"export-slip\"", after, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"notice", after, StringComparison.Ordinal); // no prices, and nobody expected any
        Assert.Equal((71.20m, stamped), (Assert.Single(Home.ExportSlips.All()).Amount, Home.ExportSlips.All()[0].Waits));
    }

    [Fact]
    public void TwoAlike_TheOneWithoutAStampIsMeant_ElseThePersonPicks()
    {
        var (first, second) = (Add(Edeka, 60m, 3), Add(Edeka, 60m, 5));
        var read = ReceiptText.Read("Edeka\nTotal 60,00");
        Assert.Null(Find(read).Sure);
        Assert.Equal(2, Find(read).Likely.Count);

        Home.ExportSlips.Stamp(first.Id, true, DateTimeOffset.UtcNow);
        Assert.Equal(second.Id, Find(read).Sure?.Id);
        Assert.Null(Find(ReceiptText.Read("Lidl\nTotal 60,00")).Sure);
        Assert.Empty(Find(ReceiptText.Read("Lidl\nTotal 60,00")).Likely);
        Home.ExportSlips.Redeem(second.Id, true, DateTimeOffset.UtcNow);
        Assert.Equal(first.Id, Find(read).Sure?.Id);
    }

    [Fact]
    public void TheAmountAlone_IsNotSure()
    {
        var slip = Add(Edeka, 60m);
        var (sure, likely) = Find(ReceiptText.Read("Total 60,00"));
        Assert.Null(sure);
        Assert.Equal(slip.Id, Assert.Single(likely).Id);
    }

    [Fact]
    public async Task AnotherAmountOnTheSameDay_CanStillBeSavedAsItsOwnPurchase()
    {
        var slip = Add(Edeka, 62.35m);
        var (address, page, _) = await ScanAsync(Paper("Edeka", 1, "55,10"), "stamped");
        Assert.Contains(slip.Id, page, StringComparison.Ordinal);
        Assert.Contains("Anderer Einkauf", page, StringComparison.Ordinal);
        Assert.Contains("name=\"total\" value=\"55.10\"", page, StringComparison.Ordinal);

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path,
            [new(ReceiptCheck.Marker, "1"), new("market", Edeka.Id), new("date", Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "55.10")]);
        Assert.Equal([55.10m, 62.35m], Home.ExportSlips.All().Select(s => s.Amount).Order());
    }

    [Fact]
    public async Task AScannedForm_IsPaper_EvenWhenTheShopIsMostlyDigital()
    {
        var slip = Add(Lidl, 80m);
        Home.ExportSlips.GoDigital(slip.Id, true);
        var (_, page, _) = await ScanAsync(Paper("Lidl", 1, "80,00"), "unsure");
        Assert.Contains("name=\"stamped\" value=\"1\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"digital\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"redeemed\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("node/3")] // a shop at home, from a page loaded earlier
    public async Task AFormWithoutAShopAbroad_IsKeptUntilOneIsChosen(string market)
    {
        var (address, page, _) = await ScanAsync(Paper("Unbekannt", 1, "71,20"), "stamped");
        Assert.DoesNotContain("Migros Demo", page, StringComparison.Ordinal); // gives no slips
        var id = System.Web.HttpUtility.ParseQueryString(address.Query)[ReceiptUploadEndpoints.ReceiptParam]!;

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, [new(ReceiptCheck.Marker, id), new("market", market), new("date", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "71.20")]);
        Assert.StartsWith($"{address.PathAndQuery}&{ShoppingPriceEndpoints.NoSlipParam}=", saved.RequestMessage!.RequestUri!.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains("Für diesen Einkauf gibt es keinen Ausfuhrschein.</", WebUtility.HtmlDecode(await saved.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.NotNull(Drafts.ReceiptTextOf(id));
        Assert.Empty(Home.ExportSlips.All());

        using var chosen = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, [new(ReceiptCheck.Marker, id), new("market", Edeka.Id), new("date", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "71.20")]);
        Assert.Null(Drafts.ReceiptTextOf(id));
        Assert.Equal("Edeka Demo", Assert.Single(Home.ExportSlips.All()).Market);
    }

    [Theory]
    [InlineData("open", false)]
    [InlineData("stamped", true)]
    public async Task ANewForm_IsSavedAsPaper_WhereTheLastSlipWasDigital(string stamp, bool stamped)
    {
        var digital = Add(Lidl, 80m, 5);
        Home.ExportSlips.GoDigital(digital.Id, true);
        var (address, page, _) = await ScanAsync(Paper("Lidl", 1, "90,00"), stamp);
        Assert.Contains($"name=\"{SlipEndpoints.PaperField}\" value=\"1\"", page, StringComparison.Ordinal);

        List<KeyValuePair<string, string>> fields =
            [new(ReceiptCheck.Marker, "1"), new(SlipEndpoints.PaperField, "1"), new("market", Lidl.Id), new("date", Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "90.00")];
        if (stamped)
        {
            fields.Add(new(SlipEndpoints.StampedField, "1"));
        }

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, [.. fields]);
        var slip = Home.ExportSlips.All().Single(s => s.Amount == 90m);
        Assert.Equal((false, stamped), (slip.Digital, slip.Waits));
        Assert.True(Saved(digital.Id).Digital);
    }

    [Fact]
    public async Task AFormWithItems_ShowsItsSlipAndTheSave_WithNothingTickedOnTheList()
    {
        var slip = Add(Edeka, 62.35m);
        var (_, page, _) = await ScanAsync(Paper("Edeka", 1, "55,10").Replace("Total", "Seife 20,10\nWaschmittel 35,00\nTotal", StringComparison.Ordinal), "open");
        Assert.DoesNotContain("Einkaufsliste ist leer", page, StringComparison.Ordinal);
        Assert.Contains(slip.Id, page, StringComparison.Ordinal);
        Assert.Contains("name=\"total\" value=\"55.10\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"price\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFormWithItems_KeepsThePrices_WhenSomethingIsTicked()
    {
        _list.Toggle(ShoppingList.KeyOf("Milch"));
        var (address, page, _) = await ScanAsync(Paper("Edeka", 1, "55,10").Replace("Total", "Seife 20,10\nWaschmittel 35,00\nTotal", StringComparison.Ordinal), "open");
        Assert.Contains("name=\"price\"", page, StringComparison.Ordinal); // the line can be picked by hand
        Assert.Contains($"name=\"{SlipEndpoints.StampedField}\"", page, StringComparison.Ordinal);
        Assert.Matches("name=\"date\"[^>]* required", page);
        Assert.Matches("name=\"market\"[^>]* required", page);
        var id = System.Web.HttpUtility.ParseQueryString(address.Query)[ReceiptUploadEndpoints.ReceiptParam]!;
        KeyValuePair<string, string>[] Fields(string market, string total = "55.10")
        {
            return [new(ReceiptCheck.Marker, id), new(SlipEndpoints.PaperField, "1"), new("market", market), new("name", "Milch"), new("price", "1.20"),
                new("date", Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", total)];
        }

        // Without its shop it comes back, and nothing is lost or saved twice.
        using var back = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, Fields(""));
        Assert.StartsWith($"{address.PathAndQuery}&{ShoppingPriceEndpoints.NoSlipParam}=", back.RequestMessage!.RequestUri!.PathAndQuery, StringComparison.Ordinal);
        Assert.NotNull(Drafts.ReceiptTextOf(id));
        Assert.Empty(Home.Prices.ByItem());

        // An amount the shop's country gives no slip for comes back as well.
        // The page says why and how to go on, and keeps the shop and the day chosen by hand.
        using var low = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, Fields(Lidl.Id, "30.00"));
        var refused = WebUtility.HtmlDecode(await low.Content.ReadAsStringAsync());
        Assert.Contains("Für diesen Einkauf gibt es keinen Ausfuhrschein. „Kein Markt“ speichert nur die Preise.", refused, StringComparison.Ordinal);
        Assert.Contains($"value=\"{Lidl.Id}\" selected", refused, StringComparison.Ordinal);
        Assert.Contains($"value=\"{Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\"", refused, StringComparison.Ordinal);
        Assert.DoesNotContain("keinen Ausfuhrschein", page, StringComparison.Ordinal);
        Assert.NotNull(Drafts.ReceiptTextOf(id));
        Assert.Empty(Home.Prices.ByItem());
        Assert.Empty(Home.ExportSlips.All());

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path, Fields(Edeka.Id));
        var after = await saved.Content.ReadAsStringAsync();
        Assert.Contains("data-testid=\"export-slip\"", after, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"digital\"", after, StringComparison.Ordinal); // it is on paper
        Assert.Equal(55.10m, Assert.Single(Home.ExportSlips.All()).Amount);
    }

    [Fact]
    public async Task AFormWithItems_FromAShopThatIsNotSaved_KeepsItsPricesWithoutASlip()
    {
        _list.Toggle(ShoppingList.KeyOf("Milch"));
        var (address, page, _) = await ScanAsync(Paper("Drogerie", 1, "55,10").Replace("Total", "Seife 20,10\nWaschmittel 35,00\nTotal", StringComparison.Ordinal), "open");
        Assert.Contains($"<option value=\"{SlipEndpoints.NoSlipShop}\">Kein Markt</option>", page, StringComparison.Ordinal);
        Assert.Matches("name=\"date\"[^>]* min=\"", page);
        var id = System.Web.HttpUtility.ParseQueryString(address.Query)[ReceiptUploadEndpoints.ReceiptParam]!;

        using var saved = await _client.PostFormAsync(address.PathAndQuery, ShoppingPriceEndpoints.Path,
            [new(ReceiptCheck.Marker, id), new(SlipEndpoints.PaperField, "1"), new("market", SlipEndpoints.NoSlipShop), new("name", "Milch"), new("price", "1.20"),
                new("date", Today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), new("total", "55.10")]);
        Assert.Null(Drafts.ReceiptTextOf(id));
        Assert.NotEmpty(Home.Prices.ByItem());
        Assert.Empty(Home.ExportSlips.All());
    }

    [Fact]
    public async Task AFormOfItsOwn_OffersNoWayAroundItsShop()
    {
        var (_, page, _) = await ScanAsync(Paper("Unbekannt", 1, "71,20"), "stamped");
        Assert.DoesNotContain($"value=\"{SlipEndpoints.NoSlipShop}\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAmountTooSmallForAForm_WasReadWrong_AndIsNotOffered()
    {
        var (_, page, _) = await ScanAsync(Paper("Edeka", 1, "5,51"), "stamped");
        Assert.DoesNotContain("name=\"total\"", page, StringComparison.Ordinal);
        Assert.Contains("receipt-text", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATripAtHome_DoesNotHideTheShopAbroad()
    {
        _list.ChooseTrip(Swiss.Id);
        Home.Markets.ToggleFavourite(Lidl.Id); // one shop abroad is left
        var (_, page, _) = await ScanAsync(Paper("Unbekannt", 1, "71,20"), "stamped");
        Assert.Contains($"value=\"{Edeka.Id}\" selected", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADigitalSlipOfToday_CannotBeRedeemedYet()
    {
        _ = Add(Lidl, 80m, 0);
        Home.ExportSlips.GoDigital(Home.ExportSlips.All()[0].Id, true);
        var page = await List();
        Assert.Contains("1 offen, 0 zum Einl\u00f6sen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"redeemed\"", page, StringComparison.Ordinal);
    }

    private (ExportSlip? Sure, IReadOnlyList<ExportSlip> Likely) Find(ReceiptReading paper) =>
        PaperSlip.Find(Home.ExportSlips.All(), Home.Markets.Favourites(), paper);

    [Fact]
    public async Task ADigitalSlip_NeedsNoStampAndNoPaper_AndTheShopKeepsIt()
    {
        var slip = Add(Lidl, 80m, 0);
        Assert.Contains("Zoll-App, in einigen Filialen", await List(), StringComparison.Ordinal);
        using var tap = await _client.PostFormAsync(ShoppingEndpoints.PagePath, SlipEndpoints.StepPath, [new("id", slip.Id), new("digital", "1")]);

        var page = await List();
        Assert.Contains("in der Zoll-App anmelden", page, StringComparison.Ordinal);
        Assert.DoesNotContain("am Zoll stempeln lassen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Zoll-App, in einigen Filialen", page, StringComparison.Ordinal);

        // The next one of that shop, from before today, only waits for its redemption.
        Home.ExportSlips.Redeem(slip.Id, true, DateTimeOffset.UtcNow);
        Assert.Null(Saved(slip.Id).StampedAt);
        var next = Add(Lidl, 90m);
        Assert.True(next.Digital);
        Assert.False(Add(Edeka, 90m, 200).Digital);
        _list.ChooseTrip(Lidl.Id);
        page = await List();
        Assert.Contains("an der Kasse einlösen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Mitnehmen", page, StringComparison.Ordinal);

        // The newest slip there turns out to be stamped paper: back to paper.
        Home.ExportSlips.Stamp(slip.Id, true, DateTimeOffset.UtcNow);
        Assert.False(Add(Lidl, 95m).Digital);
    }

    [Fact]
    public async Task TheCustomsApp_IsSuggestedOnlyWhereTheChainTakesPart()
    {
        _list.ChooseTrip(Edeka.Id);
        Assert.DoesNotContain("Zoll-App, in einigen Filialen", await List(), StringComparison.Ordinal);
        _list.ChooseTrip(Lidl.Id);
        Assert.Contains("Zoll-App, in einigen Filialen", await List(), StringComparison.Ordinal);
    }

    private async Task<string> List() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ShoppingEndpoints.PagePath, UriKind.Relative)));
}
