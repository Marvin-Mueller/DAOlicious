namespace DAOlicious.Web.Tests;

/// <summary>Receipt check (/shopping/receipt): a ticked line becomes the item's product, never over one set before (wish 11c).</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task Receipt_TickedLineBecomesOurProduct_ButNeverReplacesOneSetBefore()
    {
        _ = _list.AddOwn("Milch");
        _ = _list.AddOwn("Butter");
        var check = await ReadReceiptAsync("COOP\nValflora Milch UHT 1l   1.65\nButter Floralp 250g   3.20\n");
        Assert.Contains("Als unser Produkt merken", check, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Milch: diese Zeile als unser Produkt merken\"", check, StringComparison.Ordinal);
        Assert.Contains("name=\"line\" value=\"Valflora Milch UHT 1l\"", check, StringComparison.Ordinal);

        _ = await PostFieldsAsync(Shopping.ShoppingPriceEndpoints.Path, ReceiptForm(("Milch", "Valflora Milch UHT 1l", true), ("Butter", "Butter Floralp 250g", false)));
        var page = await PageAsync("/shopping");
        Assert.Contains("Unser Produkt: Valflora Milch UHT 1l", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Butter Floralp", page, StringComparison.Ordinal);

        // A product already set is never offered again nor replaced, even when posted.
        var again = await ReadReceiptAsync("COOP\nM-Budget Milch 1l   1.10\n");
        Assert.DoesNotContain("Milch: diese Zeile als unser Produkt merken", again, StringComparison.Ordinal);
        _ = await PostFieldsAsync(Shopping.ShoppingPriceEndpoints.Path, ReceiptForm(("Milch", "M-Budget Milch 1l", true)));
        Assert.Contains("Unser Produkt: Valflora Milch UHT 1l", await PageAsync("/shopping"), StringComparison.Ordinal);
    }

    private static List<KeyValuePair<string, string>> ReceiptForm(params (string Name, string Line, bool Keep)[] rows)
    {
        List<KeyValuePair<string, string>> fields = [new(Shopping.Receipts.ReceiptCheck.Marker, "1")];
        foreach (var ((name, line, keep), i) in rows.Select((r, i) => (r, i)))
        {
            fields.AddRange([new("name", name), new("price", ""), new("line", line), new("source", "")]);
            if (keep)
            {
                fields.Add(new("keep", i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }

        return fields;
    }
}
