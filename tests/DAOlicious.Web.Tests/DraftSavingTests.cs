using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Open drafts around saving: drafts being saved stay out of the list and cannot be
/// discarded, a failed save keeps what was typed, and edits move the expiry.
/// </summary>
public sealed class DraftSavingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"drafts-saving-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private DraftStore Store() => new(_root, TimeProvider.System);

    private string ReadDraft(string json)
    {
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(Path.Combine(_root, id)).FullName;
        File.WriteAllText(Path.Combine(dir, "draft.json"), json);
        return id;
    }

    private string Folder(string id) => Path.Combine(_root, id);

    [Fact]
    public void DraftWithQueuedSave_IsNotListedAndCannotBeDiscarded()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        var jobs = new ImportJobScheduler(TimeProvider.System);
        _ = Assert.Single(jobs.OpenDrafts(store));

        _ = jobs.EnqueueSaveDraft(id);

        Assert.True(jobs.IsSaving(id));
        Assert.Empty(jobs.OpenDrafts(store));
        Assert.False(jobs.TryDiscard(store, id));
        Assert.True(Directory.Exists(Folder(id)));
    }

    [Fact]
    public void SavedDraft_CannotBeDiscarded()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        store.MarkSaved(id);

        Assert.False(new ImportJobScheduler(TimeProvider.System).TryDiscard(store, id));
        Assert.True(Directory.Exists(Folder(id)));
    }

    [Fact]
    public void OpenDraft_IsDiscarded_InvalidIdIsRefused()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        var jobs = new ImportJobScheduler(TimeProvider.System);

        Assert.False(jobs.TryDiscard(store, "../x"));
        Assert.True(jobs.TryDiscard(store, id));
        Assert.False(Directory.Exists(Folder(id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DiscardedDraft_LeavesTheRoundButton(bool wasRead)
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        var jobs = Ended(id, wasRead);
        Assert.Equal(wasRead ? ImportActivityState.Check : ImportActivityState.Failed, OnTheButton(jobs, store));

        Assert.True(jobs.TryDiscard(store, id));

        Assert.Equal(ImportActivityState.None, OnTheButton(jobs, store));
    }

    [Fact]
    public void DraftDeletedElsewhere_LeavesTheRoundButton()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        var jobs = Ended(id, wasRead: true);

        store.Delete(id); // as the worker does with a reading that was corrected meanwhile

        Assert.Equal(ImportActivityState.None, OnTheButton(jobs, store));
    }

    private static ImportActivityState OnTheButton(ImportJobScheduler jobs, DraftStore store) =>
        ImportActivity.Of(jobs, store, HouseholdRegistry.HomeId).State;

    /// <summary>A reading a person started that has ended and that nobody has looked at yet.</summary>
    private static ImportJobScheduler Ended(string draft, bool wasRead)
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);
        var job = jobs.RunInBackground(jobs.EnqueueExtractDraft(draft));
        _ = jobs.MarkRunning(job);
        jobs.Complete(job, wasRead ? ImportOutcome.Success("ok") : ImportOutcome.Failed("nein"));
        return jobs;
    }

    [Fact]
    public async Task Worker_CompletesJobWhenSavedMarkerCannotBeWritten()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Kuchen", "ingredients": ["200 g Mehl"]}""");
        // A directory where the marker file should go: writing it fails like a vanished folder.
        _ = Directory.CreateDirectory(Path.Combine(Folder(id), "saved"));
        var importer = new BlockingImporter();
        importer.Release(ImportOutcome.Success("gespeichert"));
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(store);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(
            jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var job = jobs.EnqueueSaveDraft(id);

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal(ImportJobState.Succeeded, jobs.Find(job.Id)!.State);
    }

    [Fact]
    public void Open_ReadsNonTextValuesAsMissing()
    {
        _ = ReadDraft("""{"title": 42, "ingredients": ["1 Ei"], "source_kind": ["photo"]}""");
        _ = ReadDraft("""{"title": {"x": 1}}""");

        var open = Assert.Single(Store().Open());
        Assert.Equal(string.Empty, open.Title);
        Assert.Equal("text", open.SourceKind);
    }

    [Fact]
    public void KeepTyped_KeepsParsedFieldsAndDoesNotWipeReadLines()
    {
        var store = Store();
        var id = ReadDraft("""
            {"title": "Gelesen", "ingredients": ["1 Ei"], "instructions": ["Rühren"],
             "prep_time_minutes": 5, "servings": 2}
            """);

        store.KeepTyped(id, new RecipeFormInput
        {
            Title = " ",
            Ingredients = string.Empty,
            Steps = "Backen",
            Prep = "abc",
            Cook = "30",
            Servings = "4",
        });

        var draft = store.Read(id)!;
        Assert.Equal("Gelesen", draft.Title);
        Assert.Equal(["1 Ei"], draft.Ingredients);
        Assert.Equal(["Backen"], draft.Instructions);
        Assert.Equal(new RecipeNumbers(5, 30, null, 4), draft.Numbers);
    }

    [Fact]
    public void SaveCorrections_MovesTheExpiry()
    {
        var store = Store();
        var id = ReadDraft("""{"title": "Alt", "ingredients": ["1 Ei"]}""");
        Directory.SetLastWriteTimeUtc(Folder(id), DateTime.UtcNow - TimeSpan.FromDays(2));

        _ = store.SaveCorrections(id, "Neu", ["1 Ei"], []);

        var open = Assert.Single(store.Open());
        Assert.True(open.KeptUntil > DateTimeOffset.UtcNow + DraftStore.Lifetime - TimeSpan.FromMinutes(1));
    }
}
