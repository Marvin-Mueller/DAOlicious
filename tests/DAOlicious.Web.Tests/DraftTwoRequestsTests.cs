using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;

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
                    _ = store.SaveCorrections(id, "Kuchen", lines, lines);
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
    public async Task Discard_RemovesTheDraft_AlsoWhileAnotherRequestWritesIt()
    {
        var store = Store();
        for (var round = 0; round < 100; round++)
        {
            var id = store.CreateBlank();
            using var stop = new CancellationTokenSource();
            var writing = Task.Run(
                () =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        _ = store.SaveCorrections(id, "Kuchen", ["200 g Mehl"], ["Backen."]);
                    }
                },
                CancellationToken.None);

            await Task.WhenAll(
                Task.Run(() => store.Delete(id), CancellationToken.None),
                Task.Run(() => store.Delete(id), CancellationToken.None));
            await stop.CancelAsync();
            await writing;

            Assert.Null(store.Read(id));
        }

        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public void WhatACrashLeftWhileDeleting_GoesWithTheNextDraft()
    {
        var store = Store();
        var left = Directory.CreateDirectory(Path.Combine(_root, $"{Guid.NewGuid():N}.{Guid.NewGuid():N}.gone")).FullName;

        _ = store.CreateBlank();

        Assert.False(Directory.Exists(left));
    }

    [Theory]
    [InlineData("discard")]
    [InlineData("save")]
    [InlineData("units")]
    public async Task ASecondDevice_IsToldThatTheDraftIsGone(string action)
    {
        using var host = new RecipeListEndpointTests();
        host.Setup(new RecipeDetail(
            "risotto", "Risotto", "https://example.org/risotto", Verdict.Green, false,
            [new("200 g Reis", "reis", 200, "g", "Defining")], [], ["Kochen."]));
        var drafts = host.Services.GetRequiredService<DraftStore>();
        var id = drafts.CreateBlank();
        var page = $"/import/draft/{id}";
        var token = await host.Client.TokenAsync(page);
        drafts.Delete(id);

        using var form = new FormUrlEncodedContent(
        [
            new(PageForm.TokenField, token), new("_handler", "draft-form"), new("Form.Action", action),
            new("Form.Title", "Kuchen"), new("Form.Ingredients", "200 g Mehl"), new("Form.Steps", "Backen."),
        ]);
        using var answer = await host.Client.PostAsync(new Uri(page, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Contains("Entwurf nicht gefunden", WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync()), StringComparison.Ordinal);
    }

    [Fact]
    public void ADraftDiscardedMeanwhile_IsGoneForTheOtherRequest()
    {
        var store = Store();
        var id = store.CreateBlank();
        store.Delete(id);

        store.DropUnsaved(id);
        Assert.False(store.SaveCorrections(id, "Kuchen", ["200 g Mehl"], ["Backen."]));
        Assert.False(store.RequestUnits(id, "uk"));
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
