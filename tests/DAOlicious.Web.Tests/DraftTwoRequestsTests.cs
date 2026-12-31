using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>Two requests on one draft at the same moment: a second tap, a second device, a page still loading.</summary>
public sealed class DraftTwoRequestsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"drafts-two-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private DraftStore Store() => new(_root, TimeProvider.System);

    [Fact]
    public async Task AReader_NeverSeesAHalfWrittenDraft()
    {
        var store = Store();
        var id = store.CreateBlank();
        var lines = Enumerable.Range(0, 2000).Select(static n => $"{n} g Mehl").ToList();
        using var stop = new CancellationTokenSource();

        var writing = Task.Run(
            () =>
            {
                while (!stop.IsCancellationRequested)
                {
                    store.SaveCorrections(id, "Kuchen", lines, lines);
                }
            },
            CancellationToken.None);
        try
        {
            for (var read = 0; read < 500; read++)
            {
                var draft = store.Read(id);
                Assert.NotNull(draft);
                Assert.Contains(draft.Ingredients.Count, new[] { 0, lines.Count });
            }
        }
        finally
        {
            await stop.CancelAsync();
            await writing;
        }
    }

    [Fact]
    public void ADraftDiscardedMeanwhile_IsGoneForTheOtherRequest()
    {
        var store = Store();
        var id = store.CreateBlank();
        store.Delete(id);

        store.DropUnsaved(id);
        store.SaveCorrections(id, "Kuchen", ["200 g Mehl"], ["Backen."]);
        store.SaveSourceUrl(id, "https://example.org/kuchen");
        store.SaveBook(id, null);
        store.KeepTyped(id, new Typed { Title = "Kuchen" });
        store.KeepUnsaved(id, new Typed { Title = "Kuchen" });

        Assert.Null(store.Read(id));
        Assert.Null(store.Book(id));
        Assert.Null(store.Comeback(id));
        Assert.Null(store.Unsaved<Typed>(id));
        Assert.Empty(store.ChangesOf(id));
        Assert.False(Directory.Exists(store.FolderOf(id)));
    }

    [Fact]
    public void AnEmptyDraftFile_ReadsAsNoDraft()
    {
        var store = Store();
        var id = store.CreateBlank();
        File.WriteAllText(store.DraftFileOf(id), string.Empty);

        Assert.Null(store.Read(id));
    }

    private sealed class Typed : RecipeFormInput;
}
