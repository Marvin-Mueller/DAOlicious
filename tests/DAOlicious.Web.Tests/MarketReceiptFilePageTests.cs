using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping.Receipts;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>Receipt photo or PDF (wish 11a stage 2): the read text is checked like pasted text, then deleted.</summary>
public sealed partial class MarketEndpointsTests
{
    [Fact]
    public async Task ReceiptFile_ReadText_IsCheckedOnTheSameForm_AndDeletedWhenSaved()
    {
        _ = _list.AddOwn("Milch");
        var drafts = _factory.Services.GetRequiredService<DraftStore>();
        await using var pdf = new MemoryStream("%PDF-"u8.ToArray());
        var id = await drafts.CreateReceiptAsync(new DraftFile("beleg.pdf", "application/pdf", pdf), CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "receipt.json"), """{"text":"COOP City\nVollmilch UHT 1l   1.65\n02.01.2030"}""");

        var html = await PageAsync($"{ReceiptCheck.PagePath}?{ReceiptUploadEndpoints.ReceiptParam}={id}");

        Assert.Contains("1 passen zu deiner Liste.", html, StringComparison.Ordinal);
        Assert.Matches("value=\"1[.,]65\"", html);
        Assert.Contains($"name=\"{ReceiptCheck.Marker}\" value=\"{id}\"", html, StringComparison.Ordinal);

        _ = await PostAsync(Shopping.ShoppingPriceEndpoints.Path, new()
        {
            [ReceiptCheck.Marker] = id,
            ["date"] = "2030-01-02",
            ["name"] = "Milch",
            ["price"] = "1.65",
        });

        Assert.False(Directory.Exists(drafts.FolderOf(id)));
    }

    [Fact]
    public async Task ReceiptFile_FailedOrUnknownReading_SaysWhatToDoInstead()
    {
        _ = _list.AddOwn("Milch");

        var html = await PageAsync($"{ReceiptCheck.PagePath}?{ReceiptUploadEndpoints.ReceiptParam}=0123456789abcdef0123456789abcdef&{ReceiptUploadEndpoints.JobParam}={Guid.NewGuid()}");

        Assert.Contains("Lesen hat gerade nicht geklappt.", html, StringComparison.Ordinal);
        Assert.Contains("Noch ein Kassenzettel", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-autorefresh", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReceiptFile_UploadWithoutFile_GoesBackWithAProblem()
    {
        _ = _list.AddOwn("Milch");

        var resp = await PostAsync(ReceiptUploadEndpoints.Path, []);

        Assert.Equal($"{ReceiptCheck.PagePath}?{ReceiptUploadEndpoints.ProblemParam}=empty", resp.Headers.Location?.OriginalString);
        var html = await PageAsync(resp.Headers.Location!.OriginalString);
        Assert.Contains("Wähle ein Foto oder ein PDF.", html, StringComparison.Ordinal);
        Assert.Contains("Foto oder PDF vom Kassenzettel", html, StringComparison.Ordinal);
    }
}
