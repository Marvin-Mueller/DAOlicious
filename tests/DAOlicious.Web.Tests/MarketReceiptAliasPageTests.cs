namespace DAOlicious.Web.Tests;

/// <summary>Receipt check (/shopping/receipt): a line picked by hand fills the price and is recognised next time (wish 11b).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task Receipt_PickedLineFillsThePrice_AndMatchesOnTheNextReceipt()
    {
        _ = _list.AddOwn("Milch");
        const string text = "MIGROS\nDrink UHT 1l   1.40\n";

        var first = await ReadReceiptAsync(text);
        Assert.Contains("1 Zeile gelesen, 0 passen zu deiner Liste.", first, StringComparison.Ordinal);
        Assert.Contains("Fehlt die Zeile zu einem Artikel?", first, StringComparison.Ordinal);
        Assert.Contains("<option value=\"1.40|1000 ml|Drink UHT 1l\">", first, StringComparison.Ordinal);

        var saved = await PostAsync(Shopping.ShoppingPriceEndpoints.Path, new()
        {
            [Shopping.Receipts.ReceiptCheck.Marker] = "1",
            ["name"] = "Milch",
            ["price"] = "",
            ["source"] = "1.40|1000 ml|Drink UHT 1l",
        });
        Assert.Equal($"{Shopping.Receipts.ReceiptCheck.PagePath}?prices=1", saved.Headers.Location?.OriginalString);
        Assert.Matches("Zuletzt 1[.,]40", await PageAsync("/shopping"));

        var second = await ReadReceiptAsync(text.Replace("1.40", "1.45", StringComparison.Ordinal));
        Assert.Contains("1 Zeile gelesen, 1 passen zu deiner Liste.", second, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"source\" class", second, StringComparison.Ordinal);
    }

    private async Task<string> ReadReceiptAsync(string text)
    {
        var read = await PostAsync(Shopping.Receipts.ReceiptCheck.PagePath, new()
        {
            ["_handler"] = "receipt-read",
            ["Text"] = text,
        });
        return System.Net.WebUtility.HtmlDecode(await read.Content.ReadAsStringAsync());
    }
}
