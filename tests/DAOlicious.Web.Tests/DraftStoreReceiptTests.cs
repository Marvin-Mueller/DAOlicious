using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>Receipt folders in the draft store (wish 11a stage 2, ADR 0030 point 4).</summary>
public sealed class DraftStoreReceiptTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-receipt-drafts-" + Guid.NewGuid().ToString("N"));
    private readonly DraftStore _store;

    public DraftStoreReceiptTests()
    {
        _store = new DraftStore(_dir, TimeProvider.System);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private async Task<string> CreateAsync()
    {
        await using var photo = new MemoryStream([1, 2, 3]);
        return await _store.CreateReceiptAsync(new DraftFile("../../beleg.jpg", "image/jpeg", photo), CancellationToken.None);
    }

    [Fact]
    public async Task Receipt_IsMarked_HasNoTextUntilRead_AndNeverShowsAsAnOpenDraft()
    {
        var id = await CreateAsync();

        Assert.True(_store.IsReceipt(id));
        Assert.Null(_store.ReceiptTextOf(id));
        Assert.True(File.Exists(Path.Combine(_store.FolderOf(id), "input", "01.jpg")));
        Assert.Empty(_store.Open());

        await File.WriteAllTextAsync(Path.Combine(_store.FolderOf(id), "receipt.json"), """{"text":"Migros\nMilch 1.65","source":"claude"}""");
        Assert.Equal("Migros\nMilch 1.65", _store.ReceiptTextOf(id));
    }

    [Fact]
    public async Task ReceiptText_BrokenJson_OrUnknownId_IsNull()
    {
        var id = await CreateAsync();
        await File.WriteAllTextAsync(Path.Combine(_store.FolderOf(id), "receipt.json"), "{broken");

        Assert.Null(_store.ReceiptTextOf(id));
        Assert.Null(_store.ReceiptTextOf("../etc"));
        Assert.Null(_store.ReceiptTextOf(null));
    }

    [Fact]
    public async Task DeleteReceipt_LeavesRecipeDraftsAlone()
    {
        var receipt = await CreateAsync();
        var recipe = await _store.CreateAsync([], "Linsensuppe", null, CancellationToken.None);

        _store.DeleteReceipt(recipe);
        _store.DeleteReceipt(receipt);

        Assert.True(Directory.Exists(_store.FolderOf(recipe)));
        Assert.False(Directory.Exists(_store.FolderOf(receipt)));
        Assert.False(_store.IsReceipt(recipe));
    }
}
