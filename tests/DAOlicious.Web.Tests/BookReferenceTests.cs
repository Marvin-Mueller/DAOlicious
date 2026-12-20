using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>The cookbook a recipe comes from (docs/features/cookbook-pages.md, wish 40b): input, display, extras, share text and draft.</summary>
public sealed class BookReferenceTests : IDisposable
{
    private static readonly Texts German = Texts.For(UiLanguage.German);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-book-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void From_Trims_FoldsLines_CutsToTheLimits_AndNeedsATitle()
    {
        var book = BookReference.From("  Einfach\n kochen ", " ", new string('4', 40));

        Assert.Equal(new BookReference("Einfach kochen", null, new string('4', BookReference.MaxPageLength)), book);
        Assert.Null(BookReference.From(" ", "Autorin", "42"));
        Assert.Equal(BookReference.MaxLength, BookReference.From(new string('a', 300), null, null)!.Title.Length);
    }

    [Fact]
    public void Display_NamesBook_Author_AndPage_AsFarAsKnown()
    {
        Assert.Equal("Aus „Einfach kochen“ von Ana Beispiel, S. 42", new BookReference("Einfach kochen", "Ana Beispiel", "42").Display(German));
        Assert.Equal("Aus „Einfach kochen“, S. 42–43", new BookReference("Einfach kochen", Page: "42–43").Display(German));
        Assert.Equal("From “Easy cooking” by Ana Example", new BookReference("Easy cooking", "Ana Example").Display(Texts.For(UiLanguage.Find("en")!)));
    }

    [Fact]
    public void Extras_StoreTheBook_OfferEarlierTitles_AndDropItWhenCleared()
    {
        var store = new RecipeExtrasStore(Path.Combine(_dir, "recipe-extras.json"));

        store.SetBook("a", new BookReference("Zweites Buch"));
        store.SetBook("b", new BookReference("Erstes Buch", "X", "3"));
        store.SetBook("c", new BookReference("erstes buch"));

        Assert.Equal(new BookReference("Erstes Buch", "X", "3"), store.Get("b").Book);
        Assert.Equal(["Erstes Buch", "Zweites Buch"], store.BookTitles());
        store.SetBook("a", null);
        Assert.False(store.GetAll().ContainsKey("a"));
    }

    [Fact]
    public void ShareText_NamesTheBook_InsteadOfTheSteps()
    {
        var recipe = new RecipeDetail("r1", "Gratin", "manual", Verdict.Green, false, [new("1 kg Kartoffeln", "kartoffel", null, null, "Main")], [], ["Schälen.", "Backen."]);

        var text = German.RecipeShare(recipe, "alle", book: new BookReference("Einfach kochen", Page: "42"));

        Assert.Contains("Aus „Einfach kochen“, S. 42. Die Zubereitung steht im Buch.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Schälen.", text, StringComparison.Ordinal);
        Assert.Contains("1 kg Kartoffeln", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Draft_KeepsTheBookBesideTheDraft_AndForgetsItWhenCleared()
    {
        var drafts = new DraftStore(_dir, TimeProvider.System);
        var id = Guid.NewGuid().ToString("N");
        _ = Directory.CreateDirectory(drafts.FolderOf(id));

        drafts.SaveBook(id, new BookReference("Einfach kochen", "Ana", "7"));
        Assert.Equal(new BookReference("Einfach kochen", "Ana", "7"), drafts.Book(id));

        drafts.SaveBook(id, null);
        Assert.Null(drafts.Book(id));
    }

    [Fact]
    public async Task SavedDraft_PutsTheBook_IntoTheSavingHouseholdsExtrasOnly()
    {
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
        var index = new HouseholdIndex(_dir, TimeProvider.System);
        var registry = new HouseholdRegistry(home, index, (entry, dir) => new HouseholdStores(entry.Id, new HouseholdFolder(dir), TimeProvider.System));
        var other = registry.Find(index.Create("Zweiter Haushalt").Id)!;
        var id = Guid.NewGuid().ToString("N");
        _ = Directory.CreateDirectory(other.Drafts.FolderOf(id));
        other.Drafts.SaveBook(id, new BookReference("Einfach kochen", Page: "42"));
        var importer = new BlockingImporter();
        importer.Release(ImportOutcome.Success(new TextRef("Import.Saved", []), "r1"));
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(registry);
        _ = services.AddSingleton(home.Drafts);
        _ = services.AddSingleton(home.Extras);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System, () => other.Id);
        using var worker = new ImportJobWorker(jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var job = jobs.EnqueueSaveDraft(id);

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal(new BookReference("Einfach kochen", Page: "42"), other.Extras.Get("r1").Book);
        Assert.Null(home.Extras.Get("r1").Book);
    }
}
