namespace DAOlicious.Web.Tests;

/// <summary>Prices from a receipt on the page (/shopping/receipt): read, check, save through "Note prices".</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task Receipt_ReadsMatchesAndPreselectsTheChain_ThenSavesWithItsDate()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("node/1");
        _markets.ToggleFavourite("way/2");
        _ = _list.AddOwn("Milch");

        var empty = await PageAsync(Shopping.Receipts.ReceiptCheck.PagePath);
        Assert.Contains("Text vom Kassenzettel", empty, StringComparison.Ordinal);

        var read = await PostAsync(Shopping.Receipts.ReceiptCheck.PagePath, new()
        {
            ["_handler"] = "receipt-read",
            ["Text"] = "COOP City\nVollmilch UHT 1l   1.65\nSchoggi  2.20\n02.01.2030",
        });
        var html = System.Net.WebUtility.HtmlDecode(await read.Content.ReadAsStringAsync());
        Assert.Contains("2 Zeilen gelesen, 1 passen zu deiner Liste.", html, StringComparison.Ordinal);
        Assert.Contains("Vollmilch UHT 1l", html, StringComparison.Ordinal);
        Assert.Matches("value=\"1[.,]65\"", html);
        Assert.Contains("value=\"2030-01-02\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"way/2\" selected", html);

        var saved = await PostAsync(Shopping.ShoppingPriceEndpoints.Path, new()
        {
            [Shopping.Receipts.ReceiptCheck.Marker] = "1",
            ["date"] = "2030-01-02",
            ["market"] = "way/2",
            ["name"] = "Milch",
            ["price"] = "1.65",
        });
        Assert.Equal($"{Shopping.Receipts.ReceiptCheck.PagePath}?prices=1", saved.Headers.Location?.OriginalString);
        Assert.Contains("1 Preis gespeichert.", await PageAsync($"{Shopping.Receipts.ReceiptCheck.PagePath}?prices=1"), StringComparison.Ordinal);
        // A receipt from long ago notes its prices, but ticks nothing on today's list.
        Assert.False(Assert.Single(_list.GetAll()).Done);
        Assert.Matches("Zuletzt 1[.,]65 bei Coop City", await PageAsync("/shopping"));
    }

    /// <summary>Two receipts with the same product make it ours; a row with a cleared price counts for nothing.</summary>
    [Fact]
    public async Task Receipt_TheSameProductOnTwoDays_BecomesOurs()
    {
        await File.WriteAllTextAsync(_markets.MarketsPath, MarketStoreTests.SampleJson);
        _markets.ToggleFavourite("way/2");
        _ = _list.AddOwn("Milch");
        _ = _list.AddOwn("Brot");

        foreach (var day in new[] { "2030-01-02", "2030-01-05" })
        {
            Assert.DoesNotContain("Vollmilch UHT 1l", await PageAsync("/shopping"), StringComparison.Ordinal);
            _ = await PostRowsAsync(day);
        }

        // The fresh receipt ticked the milk, and a ticked line names no product: next time it is needed again.
        _list.SetDone([(DAOlicious.Data.ShoppingList.KeyOf("Milch"), false)]);
        var page = await PageAsync("/shopping");
        Assert.Contains("Vollmilch UHT 1l</span>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ruchbrot", page, StringComparison.Ordinal);
        Assert.DoesNotContain("shop-item__note--price", page, StringComparison.Ordinal); // the product line names the market

        // Only learned, so the next receipt still offers to keep it as a choice by hand.
        var read = await PostAsync(Shopping.Receipts.ReceiptCheck.PagePath, new()
        {
            ["_handler"] = "receipt-read",
            ["Text"] = "COOP City\nVollmilch UHT 1l   1.65\n06.01.2030",
        });
        Assert.Matches("id=\"receipt-keep-\\d+\"[^>]*Milch", await read.Content.ReadAsStringAsync());
    }

    private Task<HttpResponseMessage> PostRowsAsync(string day) => PostFieldsAsync(Shopping.ShoppingPriceEndpoints.Path,
    [
        new(Shopping.Receipts.ReceiptCheck.Marker, "1"), new("date", day), new("market", "way/2"),
        new("name", "Milch"), new("price", "1.65"), new("line", "Vollmilch UHT 1l"),
        new("name", "Brot"), new("price", ""), new("line", "Ruchbrot"),
    ]);
}
