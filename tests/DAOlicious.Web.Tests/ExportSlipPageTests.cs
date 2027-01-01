using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Receipts;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Export slips on the receipt check and the shopping list, end to end.</summary>
public sealed class ExportSlipPageTests : IDisposable
{
    private static readonly Market German = new("node/1", "edeka", "Edeka Demo", "79761 Waldshut", "", 47.62, 8.21, null);
    private static readonly Market Swiss = new("node/2", "migros", "Migros Demo", "8000 Zürich", "", 47.38, 8.54, null);
    private static readonly Uri Page = new(ShoppingEndpoints.PagePath, UriKind.Relative);

    private readonly string _dir = Directory.CreateTempSubdirectory("dao-slip-page-").FullName;
    private readonly ShoppingListStore _list;
    private readonly BorderFactory _factory;

    public ExportSlipPageTests()
    {
        var markets = new MarketStore(Path.Combine(_dir, MarketStore.FileName), Path.Combine(_dir, MarketStore.FavouritesFileName));
        File.WriteAllText(
            Path.Combine(_dir, MarketStore.FavouritesFileName),
            System.Text.Json.JsonSerializer.Serialize(new[] { German, Swiss }, System.Text.Json.JsonSerializerOptions.Web));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _factory = new BorderFactory(_dir, _list, markets, new BorderTripStore(new HouseholdFolder(_dir)));
        _ = _list.AddOwn("Milch");
    }

    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <inheritdoc/>
    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Theory]
    [InlineData("node/1", "62.35", 1)]
    [InlineData("node/1", "50.00", 0)]
    [InlineData("node/2", "62.35", 0)]
    public async Task AReceiptFromAbroad_EarnsItsSlip_WhichAnUndoTakesAlong(string market, string total, int slips)
    {
        var client = _factory.CreateClient();
        using var saved = await SaveReceipt(client, market, total);

        Assert.Equal(slips, Home.ExportSlips.All().Count(s => s.Earns));
        var page = WebUtility.HtmlDecode(await saved.Content.ReadAsStringAsync());
        Assert.Equal(slips, page.Split("data-testid=\"export-slip\"").Length - 1);
        if (slips == 0)
        {
            return;
        }

        Assert.Contains("≈ 4,08\u00a0€", page, StringComparison.Ordinal);
        // The tap on the page after the receipt comes back there.
        using var tap = await client.PostFormAsync(
            saved.RequestMessage!.RequestUri!.PathAndQuery, SlipEndpoints.StepPath,
            [new("id", Home.ExportSlips.All()[0].Id), new(ShoppingPriceEndpoints.NotedParam, "1"), new("stamped", "1")]);
        Assert.Contains("name=\"redeemed\"", await tap.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.True(Home.ExportSlips.All()[0].Waits);

        var entry = Assert.Single(Home.History.Recent(DateTimeOffset.UtcNow), e => e.Source == HistorySource.Receipt);
        using var undo = await client.PostFormAsync(ShoppingEndpoints.PagePath, HistoryEndpoints.UndoPath, [new("id", entry.Id)]);
        Assert.Empty(Home.ExportSlips.All());
    }

    [Fact]
    public async Task TheReceiptCheck_AsksOnlyForOlderSlipsOfItsShop_AndNoAnswerLeavesThemOpen()
    {
        var client = _factory.CreateClient();
        var old = AddSlip(German, 80m, stamped: true);
        const string asked = "data-slips-of=\"node/1\"\\s+data-page-script"; // neither hidden nor disabled
        Assert.DoesNotMatch(asked, await ReadReceipt(client, "Migros"));
        var check = await ReadReceipt(client, "Edeka");
        Assert.Matches(asked, check);
        Assert.Contains("name=\"total\" value=\"62.35\"", check, StringComparison.Ordinal);

        using var silent = await SaveReceipt(client, German.Id, "20.00", new KeyValuePair<string, string>("slip", old.Id));
        Assert.Null(Home.ExportSlips.All().Single(s => s.Id == old.Id).RedeemedAt);
        using var said = await SaveReceipt(client, German.Id, "20.00", new KeyValuePair<string, string>("slip", old.Id), new KeyValuePair<string, string>("slips-redeemed", "1"));
        _ = Assert.NotNull(Home.ExportSlips.All().Single(s => s.Id == old.Id).RedeemedAt);
        Assert.DoesNotContain("data-testid=\"receipt-slips\"", await ReadReceipt(client, "Edeka"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BeforeTheTrip_TheListSaysWhatToTake_ThenOnlyHowToRedeem()
    {
        var client = _factory.CreateClient();
        _ = AddSlip(German, 80m, stamped: true);
        _ = _list.AddOwn("Hackfleisch", department: "meat-fish");
        _list.ChooseTrip(Swiss.Id);
        Assert.DoesNotContain("data-tour=\"shop-slips\"", await Text(client), StringComparison.Ordinal);

        _list.ChooseTrip(German.Id);
        var page = await Text(client);
        Assert.Contains("Mitnehmen", page, StringComparison.Ordinal);
        Assert.Contains("Kühltasche", page, StringComparison.Ordinal);
        Assert.DoesNotContain("an der Kasse einlösen", page, StringComparison.Ordinal);

        foreach (var item in TakeAlong.All)
        {
            using var tap = await client.PostFormAsync(ShoppingEndpoints.PagePath, SlipEndpoints.PackPath, [new("pack", item)]);
        }

        page = await Text(client);
        Assert.DoesNotContain("Mitnehmen", page, StringComparison.Ordinal);
        Assert.Contains("an der Kasse einlösen", page, StringComparison.Ordinal);

        // Unpacked again, but shopping has begun: too late to pack.
        using var undo = await client.PostFormAsync(ShoppingEndpoints.PagePath, SlipEndpoints.PackPath, [new("unpack", TakeAlong.Id)]);
        Assert.Contains("Mitnehmen", await Text(client), StringComparison.Ordinal);
        _list.Toggle(ShoppingList.KeyOf("Milch"));
        Assert.DoesNotContain("Mitnehmen", await Text(client), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("52", true)]
    [InlineData("90", false)]
    [InlineData("40", false)]
    public async Task CashIsBetter_OnlyWhenTheRefundWouldPullThePurchaseUnderTheLimit(string price, bool cash)
    {
        var client = _factory.CreateClient();
        _ = AddSlip(German, 80m, stamped: true);
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Milch", price)], German.Name, DateTimeOffset.UtcNow);
        _list.ChooseTrip(German.Id);
        _list.Toggle(ShoppingList.KeyOf("Milch"));

        Assert.Equal(cash, (await Text(client)).Contains("bar auszahlen lassen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CashIsBetter_AlsoBesideAReceiptOfToday()
    {
        var client = _factory.CreateClient();
        _ = AddSlip(German, 80m, stamped: true);
        _ = Home.ExportSlips.Add(ExportSlip.Of(German, Today, 20m, "CH")!);
        _ = _factory.Services.GetRequiredService<ShoppingPriceStore>().Note([("Milch", "52")], German.Name, DateTimeOffset.UtcNow);
        _list.ChooseTrip(German.Id);

        var sheet = await Text(client);
        Assert.Contains("72,00", sheet, StringComparison.Ordinal);
        Assert.Contains("Wird das Geld vom Einkauf abgezogen, liegt er vielleicht nicht mehr über 50 €.", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnstampedSlip_IsGoneAfterItsDeadline_AStampedOneStays()
    {
        var client = _factory.CreateClient();
        var late = Home.ExportSlips.Add(ExportSlip.Of(German, Today.AddMonths(-5), 80m, "CH")!);
        Assert.DoesNotContain("shop-slips", await Text(client), StringComparison.Ordinal);
        Home.ExportSlips.Stamp(late.Id, true, DateTimeOffset.UtcNow);
        Assert.Contains("popovertarget=\"shop-slips\" data-more-then", await Text(client), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TodaysSlip_WaitsForTheNextTrip()
    {
        var client = _factory.CreateClient();
        var slip = Home.ExportSlips.Add(ExportSlip.Of(German, Today, 80m, "CH")!);
        _list.ChooseTrip(German.Id);
        Assert.Contains("am Zoll stempeln lassen", await Text(client), StringComparison.Ordinal);
        Home.ExportSlips.Stamp(slip.Id, true, DateTimeOffset.UtcNow);
        var page = await Text(client);
        Assert.DoesNotContain("an der Kasse einlösen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Mitnehmen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TodaysReceipts_CountWithWhatTheyCameTo_EachShopForItself()
    {
        var client = _factory.CreateClient();
        _ = Home.ExportSlips.Add(ExportSlip.Of(German, Today, 62.35m, "CH")!);
        _ = Home.ExportSlips.Add(ExportSlip.Of(German, Today.AddDays(-1), 80m, "CH")!);
        _list.ChooseTrip(German.Id);
        Assert.Contains("≥ 62,35 €", await Text(client), StringComparison.Ordinal);

        _ = Home.ExportSlips.Add(ExportSlip.Of(German, Today, 20m, "CH")!);
        var page = await Text(client);
        Assert.Contains("≥ 82,35 €", page, StringComparison.Ordinal);
    }

    private ExportSlip AddSlip(Market shop, decimal total, bool stamped)
    {
        var slip = Home.ExportSlips.Add(ExportSlip.Of(shop, Today.AddDays(-20), total, "CH")!);
        Home.ExportSlips.Stamp(slip.Id, stamped, DateTimeOffset.UtcNow);
        return slip;
    }

    private static async Task<string> Text(HttpClient client) => WebUtility.HtmlDecode(await client.GetStringAsync(Page));

    private static async Task<string> ReadReceipt(HttpClient client, string shop)
    {
        using var read = await client.PostFormAsync(
            ReceiptCheck.PagePath, ReceiptCheck.PagePath,
            [new("_handler", "receipt-read"), new("Text", $"{shop}\n{Today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} 10:15\nMilch 1,19 A\nSUMME 62,35")]);
        return await read.Content.ReadAsStringAsync();
    }

    private static Task<HttpResponseMessage> SaveReceipt(HttpClient client, string market, string total, params KeyValuePair<string, string>[] more) =>
        client.PostFormAsync(ShoppingEndpoints.PagePath, ShoppingPriceEndpoints.Path,
        [
            new(ReceiptCheck.Marker, "1"), new("market", market), new("date", Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("name", "Milch"), new("price", "1.19"), new("total", total), .. more,
        ]);
}
