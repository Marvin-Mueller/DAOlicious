using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>When the nightly search for new recipes is started (ADR 0094).</summary>
public sealed class DiscoverNightlyTests : IDisposable
{
    /// <summary>02:30 in the test's zone, half an hour before the search.</summary>
    private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 24, 1, 30, 0, TimeSpan.Zero));
    private readonly ImportJobScheduler _jobs;
    private readonly List<IDisposable> _owned = [];

    /// <summary>One hour ahead of UTC.</summary>
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(1), "t", "t");

    /// <summary>A queue on the test's clock.</summary>
    public DiscoverNightlyTests()
    {
        _jobs = new ImportJobScheduler(_clock);
    }

    /// <inheritdoc/>
    public void Dispose() => _owned.ForEach(o => o.Dispose());

    [Fact]
    public void ItWaitsForTheNight_ThenQueuesOncePerDay()
    {
        using var service = Create();
        Assert.Null(service.TryQueue());

        _clock.Advance(TimeSpan.FromMinutes(30));
        var job = service.TryQueue();

        Assert.Equal((ImportJobKind.Discover, new DateOnly(2026, 12, 24)), (job!.Kind, job.Day!.Value));
        Assert.Null(service.TryQueue());
        _jobs.Complete(job.Id, ImportOutcome.Success(new TextRef("Import.Done")));
        _clock.Advance(TimeSpan.FromHours(5));
        Assert.Null(service.TryQueue());

        _clock.Advance(TimeSpan.FromHours(19));
        Assert.Equal(new DateOnly(2026, 12, 25), service.TryQueue()?.Day);
    }

    [Fact]
    public void ANightTheMachineSleptThrough_IsMadeUpFor()
    {
        using var service = Create();
        _clock.Advance(TimeSpan.FromHours(8));

        Assert.NotNull(service.TryQueue());
    }

    [Fact]
    public void AFailedSearch_IsTriedAgainLater_ThreeTimesAtMost()
    {
        using var service = Create();
        _clock.Advance(TimeSpan.FromHours(1));

        for (var i = 0; i < DiscoverNightly.MaxTries; i++)
        {
            var job = service.TryQueue();
            Assert.NotNull(job);
            _jobs.Complete(job.Id, ImportOutcome.Failed(new TextRef("Import.Failed")));
            Assert.Null(service.TryQueue());
            _clock.Advance(DiscoverNightly.RetryAfter);
        }

        Assert.Null(service.TryQueue());
    }

    [Fact]
    public void WithoutRecipes_NothingIsSearched()
    {
        using var service = Create(recipes: 0);
        _clock.Advance(TimeSpan.FromHours(1));

        Assert.Null(service.TryQueue());
    }

    [Fact]
    public async Task SwitchedOff_ItEndsAtOnce()
    {
        using var service = Create();

        await service.StartAsync(CancellationToken.None);

        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Empty(_jobs.Recent(5));
        Assert.False(new RecipeImportOptions().DiscoverRecipes);
    }

    [Fact]
    public async Task TheWorker_HandsTheDayToTheImporter()
    {
        var importer = new FakeRecipeImporter();
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        await using var provider = services.BuildServiceProvider();
        using var worker = new ImportJobWorker(
            _jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var job = _jobs.EnqueueDiscover(new DateOnly(2026, 12, 24));

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal([new DateOnly(2026, 12, 24)], importer.DiscoverCalls);
        Assert.Equal(ImportJobState.Succeeded, _jobs.Find(job.Id)!.State);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task ARunningSearch_GivesWayToAnImportAndToHomemadeLinks_ButNotToTheReRating(bool queuedBefore, bool homemade)
    {
        ImportJob Enqueue()
        {
            return homemade ? _jobs.EnqueueHomemadeRefresh(null) : _jobs.EnqueueRecipe("https://example.org/r");
        }

        if (queuedBefore)
        {
            _ = Enqueue();
        }

        var search = _jobs.RunGivingWayAsync(UntilStopped, CancellationToken.None);
        if (!queuedBefore)
        {
            _ = _jobs.EnqueueReevaluate();
            await Task.Delay(100);
            Assert.False(search.IsCompleted);
            _ = Enqueue();
        }

        Assert.False((await search.WaitAsync(TimeSpan.FromSeconds(10))).IsSuccess);
        // The next import finds nothing to stop.
        _ = _jobs.EnqueueRecipe("https://example.org/other");
    }

    private static async Task<ImportOutcome> UntilStopped(CancellationToken stop)
    {
        await Task.Delay(Timeout.Infinite, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return ImportOutcome.Failed(new TextRef("Import.Error.Cancelled"));
    }

    [Fact]
    public void TheStatus_SaysHowTheLastSearchWent_AllDayLong()
    {
        const string NoFile = "/no/such/recipes.db";
        var job = _jobs.EnqueueDiscover(new DateOnly(2026, 12, 24));
        _ = _jobs.MarkRunning(job.Id);
        Assert.Equal(new DiscoverStatus(_clock.GetUtcNow(), "Running", null, 0, null), DiscoverStatus.Read(_jobs, NoFile));

        _jobs.Complete(job.Id, ImportOutcome.Failed(new TextRef("Import.Error.Process", 1, "Portal out of reach")));
        var ended = _clock.GetUtcNow();
        _clock.Advance(ImportJobScheduler.FinishedJobRetention * 2);
        _ = _jobs.EnqueueRecipe("https://example.org/r"); // forgets the other finished jobs

        Assert.Equal(
            new DiscoverStatus(ended, "Failed", "Import.Error.Process 1 Portal out of reach", 0, null),
            DiscoverStatus.Read(_jobs, NoFile));
    }

    [Fact]
    public void TheProcess_GetsTheDayAsIsoDate()
    {
        Assert.Equal(
            ["-m", "daolicious_ingest.discover", "--db", "x.db", "--day", "2026-12-04", "--also", "Migusto"],
            PythonRecipeImporter.BuildDiscoverArgumentList("x.db", new DateOnly(2026, 12, 4), ["Migusto"]));
    }

    [Fact]
    public void ALongFailure_KeepsItsEnd_WhereTheReasonStands()
    {
        Assert.Equal("…reason", PythonRecipeImporter.End("a warning\nthe reason", 6));
        Assert.Equal("short", PythonRecipeImporter.End("short", 6));
    }

    private DiscoverNightly Create(int recipes = 1)
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton<IRecipeQuery>(new ListQuery(recipes));
        var provider = services.BuildServiceProvider();
        _owned.Add(provider);
        return new DiscoverNightly(
            _jobs, provider.GetRequiredService<IServiceScopeFactory>(), Options.Create(new RecipeImportOptions()),
            _clock, Zone, NullLogger<DiscoverNightly>.Instance);
    }

    private sealed class ListQuery(int count) : IRecipeQuery
    {
        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => null;

        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter) =>
            [.. Enumerable.Range(0, count).Select(i => new RecipeListItem($"r{i}", "Reis", "https://example.org", Verdict.Green, false, []))];
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
