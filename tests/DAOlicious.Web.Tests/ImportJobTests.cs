using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>TimeProvider whose clock only moves when the test says so.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>
/// Importer that reports a fixed progress and then blocks until the test
/// releases it, so a job can be observed while it is running.
/// </summary>
internal sealed class BlockingImporter : IRecipeImporter
{
    private readonly TaskCompletionSource<ImportOutcome> _release =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ImportProgress? ProgressToReport { get; init; }

    public void Release(ImportOutcome outcome) => _release.TrySetResult(outcome);

    public Task<ImportOutcome> ImportAsync(
        string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) => RunAsync(progress, ct);

    public Task<ImportOutcome> ReevaluateAsync(
        IProgress<ImportProgress>? progress, CancellationToken ct) => RunAsync(progress, ct);

    public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct) => RunAsync(null, ct);

    public Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct) => RunAsync(null, ct);

    public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) => RunAsync(null, ct);

    public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct) => RunAsync(null, ct);

    public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) => RunAsync(null, ct);

    private Task<ImportOutcome> RunAsync(IProgress<ImportProgress>? progress, CancellationToken ct)
    {
        if (ProgressToReport is not null)
        {
            progress?.Report(ProgressToReport);
        }

        return _release.Task.WaitAsync(ct);
    }
}

/// <summary>Importer that always throws, to check the worker survives crashes.</summary>
internal sealed class ThrowingImporter : IRecipeImporter
{
    public Task<ImportOutcome> ImportAsync(
        string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> ReevaluateAsync(
        IProgress<ImportProgress>? progress, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");

    public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) =>
        throw new InvalidOperationException("kaputt");
}

/// <summary>WebApplicationFactory with a replaceable importer (any implementation).</summary>
internal sealed class ImportTestFactory(IRecipeImporter importer) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _ = builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Daolicious:Api:Token"] = TestData.ApiToken,
                ["Daolicious:DbPath"] = ":memory:",
            }));

        _ = builder.ConfigureServices(services =>
        {
            _ = services.RemoveAll<IRecipeQuery>();
            _ = services.RemoveAll<IRecipeImporter>();
            _ = services.AddSingleton<IRecipeQuery>(new FakeRecipeQuery());
            _ = services.AddScoped(_ => importer);
        });
    }
}

/// <summary>Unit tests for the in-memory job scheduler (no worker running).</summary>
public sealed class ImportJobSchedulerTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly ImportJobScheduler _jobs;

    public ImportJobSchedulerTests()
    {
        _jobs = new ImportJobScheduler(_time);
    }

    [Fact]
    public void EnqueueRecipe_CreatesQueuedJobWithRecipeId()
    {
        var job = _jobs.EnqueueRecipe(TestData.ValidUrl);

        Assert.Equal(ImportJobState.Queued, job.State);
        Assert.Equal(ImportJobKind.Recipe, job.Kind);
        Assert.Equal(TestData.ValidId, job.RecipeId);
        Assert.Same(job, _jobs.Find(job.Id));
    }

    [Fact]
    public void EnqueueRecipe_SameUrlWhileActive_ReturnsExistingJob()
    {
        var first = _jobs.EnqueueRecipe(TestData.ValidUrl);
        var second = _jobs.EnqueueRecipe($"  {TestData.ValidUrl} ");

        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public void EnqueueRecipe_SameUrlAfterFinished_CreatesNewJob()
    {
        var first = _jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = _jobs.MarkRunning(first.Id);
        _jobs.Complete(first.Id, ImportOutcome.Success("ok"));

        var second = _jobs.EnqueueRecipe(TestData.ValidUrl);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void EnqueueReevaluate_WhileActive_ReturnsExistingJob()
    {
        var first = _jobs.EnqueueReevaluate();
        var second = _jobs.EnqueueReevaluate();

        Assert.Equal(first.Id, second.Id);
        Assert.Null(first.RecipeId);
    }

    [Fact]
    public void EnqueueTakeStock_WhileOneRuns_QueuesAnother_ButOnlyOne()
    {
        var running = _jobs.EnqueueTakeStock("walk");
        _ = _jobs.MarkRunning(running.Id);

        var next = _jobs.EnqueueTakeStock("walk");

        Assert.NotEqual(running.Id, next.Id);
        Assert.Equal(next.Id, _jobs.EnqueueTakeStock("walk").Id);
    }

    [Fact]
    public void JobsAhead_CountsRunningAndEarlierQueuedJobs()
    {
        var a = _jobs.EnqueueRecipe("https://www.chefkoch.de/rezepte/1/a.html");
        var b = _jobs.EnqueueRecipe("https://www.chefkoch.de/rezepte/2/b.html");
        var c = _jobs.EnqueueRecipe("https://www.chefkoch.de/rezepte/3/c.html");

        Assert.Equal(0, _jobs.JobsAhead(a.Id));
        Assert.Equal(2, _jobs.JobsAhead(c.Id));

        _ = _jobs.MarkRunning(a.Id);

        Assert.Equal(0, _jobs.JobsAhead(a.Id));
        Assert.Equal(1, _jobs.JobsAhead(b.Id));
        Assert.Equal(2, _jobs.JobsAhead(c.Id));
    }

    [Fact]
    public void Lifecycle_RecordsTimesProgressAndOutcome()
    {
        var job = _jobs.EnqueueReevaluate();
        _time.Advance(TimeSpan.FromSeconds(1));
        _ = _jobs.MarkRunning(job.Id);
        _jobs.ReportProgress(job.Id, new ImportProgress(2, 5, null));

        var running = _jobs.Find(job.Id)!;
        Assert.Equal(ImportJobState.Running, running.State);
        Assert.Equal(new ImportProgress(2, 5, null), running.Progress);
        _ = Assert.NotNull(running.StartedAt);

        _time.Advance(TimeSpan.FromSeconds(3));
        _jobs.Complete(job.Id, ImportOutcome.Failed("nope"));

        var done = _jobs.Find(job.Id)!;
        Assert.Equal(ImportJobState.Failed, done.State);
        Assert.Equal("nope", done.Outcome!.Message.ToString());
        Assert.Equal(TimeSpan.FromSeconds(3), done.FinishedAt - done.StartedAt);
        Assert.True(done.IsFinished);
    }

    [Fact]
    public async Task WaitForCompletionAsync_ReturnsFinalSnapshot()
    {
        var job = _jobs.EnqueueRecipe(TestData.ValidUrl);
        var wait = _jobs.WaitForCompletionAsync(job.Id, CancellationToken.None);
        Assert.False(wait.IsCompleted);

        _ = _jobs.MarkRunning(job.Id);
        _jobs.Complete(job.Id, ImportOutcome.Success("fertig"));

        var done = await wait;
        Assert.Equal(ImportJobState.Succeeded, done.State);

        // Waiting on an already finished job returns immediately.
        var again = await _jobs.WaitForCompletionAsync(job.Id, CancellationToken.None);
        Assert.Equal(ImportJobState.Succeeded, again.State);
    }

    [Fact]
    public void FinishedJobs_ArePrunedAfterRetention()
    {
        var old = _jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = _jobs.MarkRunning(old.Id);
        _jobs.Complete(old.Id, ImportOutcome.Success("ok"));

        _time.Advance(ImportJobScheduler.FinishedJobRetention + TimeSpan.FromMinutes(1));
        _ = _jobs.EnqueueReevaluate(); // pruning happens on enqueue

        Assert.Null(_jobs.Find(old.Id));
    }

    [Fact]
    public void Recent_ReturnsNewestFirst()
    {
        var a = _jobs.EnqueueRecipe("https://www.chefkoch.de/rezepte/1/a.html");
        _time.Advance(TimeSpan.FromSeconds(1));
        var b = _jobs.EnqueueReevaluate();

        var recent = _jobs.Recent(5);

        Assert.Equal([b.Id, a.Id], recent.Select(j => j.Id));
    }
}

/// <summary>Tests for <see cref="ImportJobWorker"/> running single jobs.</summary>
public sealed class ImportJobWorkerTests
{
    private static (ImportJobScheduler Jobs, ImportJobWorker Worker) Create(
        IRecipeImporter importer, ILogger<ImportJobWorker>? logger = null)
    {
        var services = new ServiceCollection();
        _ = services.AddScoped(_ => importer);
        var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        var worker = new ImportJobWorker(
            jobs,
            provider.GetRequiredService<IServiceScopeFactory>(),
            logger ?? NullLogger<ImportJobWorker>.Instance);
        return (jobs, worker);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunJob_StoppedForMemory_IsNamedInTheLog(bool stopped)
    {
        var importer = new FakeRecipeImporter();
        importer.SetupOutcome(stopped ? ImportOutcome.OutOfMemory() : ImportOutcome.Failed("kaputt"));
        var log = new WarningLog();
        var (jobs, worker) = Create(importer, log);
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal(stopped ? [$"Import job {job.Id} (Recipe) stopped: the machine was short of memory"] : [], log.Warnings);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("abcdefghij", false)]
    [InlineData(DAOlicious.Web.Household.HouseholdRegistry.DemoId, true)]
    public async Task RunJob_OfTheDemoHousehold_StartsTheIngestWithoutTheModel(string? household, bool off)
    {
        var importer = new EnvironmentImporter();
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System, () => household);
        using var worker = new ImportJobWorker(
            jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);

        await worker.RunJobAsync(jobs.EnqueueVariant("r1", "a=b").Id, CancellationToken.None);

        Assert.Equal(off, importer.WithoutModel);
        Assert.False(ModelAccess.IsOff);
    }

    /// <summary>Looks at the process a job would start; starts none.</summary>
    private sealed class EnvironmentImporter : IRecipeImporter
    {
        public bool? WithoutModel { get; private set; }

        public Task<ImportOutcome> WriteVariantAsync(string recipeId, string swaps, string? onBase, CancellationToken ct)
        {
            var key = new Dictionary<string, string> { [ModelAccess.KeyName] = "test" };
            WithoutModel = !PythonRecipeImporter.StartInfoFor("python", ".", [], key).Environment.ContainsKey(ModelAccess.KeyName);
            return Task.FromResult(ImportOutcome.Failed("test"));
        }

        public Task<ImportOutcome> ImportAsync(string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<ImportOutcome> ReevaluateAsync(IProgress<ImportProgress>? progress, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class WarningLog : ILogger<ImportJobWorker>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }

    [Fact]
    public async Task RunJob_StoresImporterOutcome()
    {
        var importer = new FakeRecipeImporter();
        importer.SetupOutcome(ImportOutcome.Success("importiert"));
        var (jobs, worker) = Create(importer);
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        var done = jobs.Find(job.Id)!;
        Assert.Equal(ImportJobState.Succeeded, done.State);
        Assert.Equal("importiert", done.Outcome!.Message.ToString());
        Assert.Equal(1, importer.ImportCallCount);
    }

    [Theory]
    [InlineData("home", true)]
    [InlineData("abcdefgh23", false)]
    public async Task SavedRecipe_QueuesRatingWhatTheHouseholdsHomemadeLinksChange(string linking, bool expected)
    {
        var dir = Directory.CreateTempSubdirectory("dao-homemade-job-").FullName;
        try
        {
            var db = Path.Combine(dir, "recipes.db");
            await using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False"))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL);
                    CREATE TABLE homemade_links (household_id TEXT NOT NULL, canonical_name TEXT NOT NULL, recipe_id TEXT NOT NULL);
                    INSERT INTO recipes VALUES ('stock', 'Unsere Bouillon');
                    INSERT INTO homemade_links VALUES (@household, 'bouillon', 'stock');
                    """;
                _ = cmd.Parameters.AddWithValue("@household", linking);
                _ = await cmd.ExecuteNonQueryAsync();
            }

            var services = new ServiceCollection();
            _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            _ = services.AddSingleton(new Household.SharedRecipes(db, dir));
            await using var provider = services.BuildServiceProvider();
            var jobs = new ImportJobScheduler(TimeProvider.System);
            using var worker = new ImportJobWorker(
                jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
            var job = jobs.EnqueueRecipe(TestData.ValidUrl);

            await worker.RunJobAsync(job.Id, CancellationToken.None);

            Assert.Equal(ImportJobState.Succeeded, jobs.Find(job.Id)!.State);
            var refresh = jobs.Recent(5).SingleOrDefault(j => j.Kind == ImportJobKind.Homemade);
            Assert.Equal(expected, refresh is { Ingredient: null, HomemadeRecipe: null, HouseholdId: null });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewRecipe_IsNotedInTheHistory_AndAFullVolumeDoesNotStopTheJob(bool full)
    {
        using var dir = new TestDataDir("dao-note-job-");
        _ = Directory.CreateDirectory(dir);
        var db = Path.Combine(dir, "recipes.db");
        void Execute(string sql)
        {
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Pooling=False");
            conn.Open();
            using var cmd = conn.CreateCommand();
#pragma warning disable CA2100 // Fixed SQL of this test.
            cmd.CommandText = sql;
#pragma warning restore CA2100
            _ = cmd.ExecuteNonQuery();
        }

        Execute("""
            CREATE TABLE recipes (id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL,
                verdict INTEGER NOT NULL, has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL,
                flags_json TEXT NOT NULL, instructions_json TEXT NOT NULL DEFAULT '[]',
                prep_time_minutes INTEGER, cook_time_minutes INTEGER, rest_time_minutes INTEGER,
                total_time_minutes INTEGER, image_path TEXT, origin TEXT, ingested_at TEXT NOT NULL);
            """);
        if (full)
        {
            // Nothing can be written where a folder has the file's name.
            _ = Directory.CreateDirectory(Path.Combine(dir, History.HistoryStore.FileName));
        }

        var importer = new FakeRecipeImporter
        {
            OnImport = () => Execute("""
                INSERT OR REPLACE INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at)
                    VALUES ('gratin', 'Gratin', 'manual', 0, 0, '[]', '[]', '2026-12-08')
                """),
        };
        importer.SetupOutcome(ImportOutcome.Success(Localization.TextRef.Raw("ok"), "gratin"));
        var home = new Household.HouseholdStores(Household.HouseholdRegistry.HomeId, new Household.HouseholdFolder(dir), TimeProvider.System);
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        _ = services.AddSingleton(new Household.SharedRecipes(db, dir));
        _ = services.AddSingleton(new Household.HouseholdRegistry(home));
        _ = services.AddSingleton(TimeProvider.System);
        await using var provider = services.BuildServiceProvider();
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(
            jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);

        // The second import finds it there already and is no addition.
        for (var i = 0; i < 2; i++)
        {
            var job = jobs.EnqueueRecipe(TestData.ValidUrl);
            await worker.RunJobAsync(job.Id, CancellationToken.None);
            Assert.Equal(ImportJobState.Succeeded, jobs.Find(job.Id)!.State);
        }

        if (!full)
        {
            Assert.Equal(("gratin", "Gratin"), Assert.Single(home.History.Recent(DateTimeOffset.UtcNow)) is var note ? (note.RecipeId, note.Title) : default);
        }
    }

    [Fact]
    public async Task RunJob_ForwardsProgressIntoJob()
    {
        var importer = new BlockingImporter { ProgressToReport = new ImportProgress(3, 7, null) };
        var (jobs, worker) = Create(importer);
        var job = jobs.EnqueueReevaluate();

        var run = worker.RunJobAsync(job.Id, CancellationToken.None);
        Assert.Equal(new ImportProgress(3, 7, null), jobs.Find(job.Id)!.Progress);
        Assert.Equal(ImportJobState.Running, jobs.Find(job.Id)!.State);

        importer.Release(ImportOutcome.Success("3 neu bewertet, 0 übersprungen."));
        await run;

        Assert.Equal(ImportJobState.Succeeded, jobs.Find(job.Id)!.State);
    }

    [Fact]
    public async Task RunJob_ImporterThrows_JobFailsWithoutCrashingWorker()
    {
        var (jobs, worker) = Create(new ThrowingImporter());
        var job = jobs.EnqueueRecipe(TestData.ValidUrl);

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        var done = jobs.Find(job.Id)!;
        Assert.Equal(ImportJobState.Failed, done.State);
        Assert.Contains("kaputt", done.Outcome!.Message.ToString(), StringComparison.Ordinal);
    }
}

/// <summary>Tests for the Progress-line parser shared with the Python CLI.</summary>
public sealed class ParseProgressLineTests
{
    [Fact]
    public void ParsesCurrentTotalAndUrl() =>
        Assert.Equal(
            new ImportProgress(2, 5, TestData.ValidUrl),
            RecipeImportHelper.ParseProgressLine($"Progress: 2/5 {TestData.ValidUrl}"));

    [Fact]
    public void ParsesLineWithoutUrl() =>
        Assert.Equal(new ImportProgress(1, 1, null), RecipeImportHelper.ParseProgressLine("Progress: 1/1"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  OK      chefkoch-1  verdict=Green  https://x")]
    [InlineData("Summary: 1 refreshed, 0 skipped, 0 failed.")]
    [InlineData("Progress: 1/0")]
    public void OtherLines_ReturnNull(string? line) =>
        Assert.Null(RecipeImportHelper.ParseProgressLine(line));
}

/// <summary>End-to-end tests for the status page and the background worker.</summary>
public sealed class ImportStatusPageTests
{
    private static async Task<ImportJob> WaitForStateAsync(
        IImportJobScheduler jobs, Guid id, ImportJobState state)
    {
        for (var i = 0; i < 200; i++)
        {
            var job = jobs.Find(id);
            if (job?.State == state)
            {
                return job;
            }

            await Task.Delay(10);
        }

        throw new TimeoutException($"Job never reached {state}.");
    }

    [Fact]
    public async Task RunningJob_ShowsTheRecipeTakingShape_ThenRedirectsToRecipe()
    {
        var importer = new BlockingImporter();
        await using var factory = new ImportTestFactory(importer);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();

        var job = jobs.EnqueueRecipe(TestData.ValidUrl);
        _ = await WaitForStateAsync(jobs, job.Id, ImportJobState.Running);

        var running = await client.GetStringAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.Contains($"data-forming-job=\"{job.Id}\"", running, StringComparison.Ordinal);
        Assert.Contains("Wird hinzugefügt", System.Net.WebUtility.HtmlDecode(running), StringComparison.Ordinal);

        // What the import has read so far stands on the page.
        jobs.Sketch(job.Id, new ImportSketch("Zitronenreis", Ingredients: ["200 g Reis"]));
        var known = await client.GetStringAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.Contains("Zitronenreis", known, StringComparison.Ordinal);
        Assert.Contains("200 g Reis", known, StringComparison.Ordinal);

        // As pictures as soon as the import names the foods; the time lights up with them.
        jobs.Sketch(job.Id, new ImportSketch(null, Foods: [new("Sumach"), new("Reis", "rice")], Minutes: 35));
        var pictured = await client.GetStringAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.True(pictured.IndexOf("#rice", StringComparison.Ordinal) < pictured.IndexOf("Sumach", StringComparison.Ordinal));
        Assert.Contains("35 Min", pictured, StringComparison.Ordinal);
        Assert.Contains("\"verdict\":null", await client.GetStringAsync(new Uri($"{ImportActivity.Path}/{job.Id}", UriKind.Relative)), StringComparison.Ordinal);

        importer.Release(ImportOutcome.Success("ok"));
        _ = await WaitForStateAsync(jobs, job.Id, ImportJobState.Succeeded);

        using var done = await client.GetAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.EndsWith($"/recipe/{TestData.ValidId}", done.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reevaluate_ShowsRecipeCounter()
    {
        var importer = new BlockingImporter { ProgressToReport = new ImportProgress(2, 5, null) };
        await using var factory = new ImportTestFactory(importer);
        using var client = factory.CreateClient();
        var jobs = factory.Services.GetRequiredService<IImportJobScheduler>();

        var job = jobs.EnqueueReevaluate();
        _ = await WaitForStateAsync(jobs, job.Id, ImportJobState.Running);

        var html = await client.GetStringAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.Contains("Rezept 2 von 5", html, StringComparison.Ordinal);

        importer.Release(ImportOutcome.Success("5 neu bewertet, 0 übersprungen."));
        _ = await WaitForStateAsync(jobs, job.Id, ImportJobState.Succeeded);

        var done = await client.GetStringAsync(new Uri($"/import/status/{job.Id}", UriKind.Relative));
        Assert.Contains("5 neu bewertet", done, StringComparison.Ordinal);
        Assert.DoesNotContain("data-autorefresh", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownJob_ShowsHint()
    {
        await using var factory = new ImportTestFactory(new FakeRecipeImporter());
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri($"/import/status/{Guid.NewGuid()}", UriKind.Relative));

        Assert.Contains("nicht mehr bekannt", html, StringComparison.Ordinal);
    }
}
