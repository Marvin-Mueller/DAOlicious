using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>Only one ingest process runs at a time, also right after a start (ADR 0003).</summary>
public sealed class IngestTurnTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("ingest-turn").FullName;
    private readonly ImportJobScheduler _jobs = new(TimeProvider.System);

    public void Dispose()
    {
        _jobs.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task Turn_GoesToTheNextOnlyOnceItIsGivenBack()
    {
        var first = await _jobs.TakeTurnAsync(CancellationToken.None);
        var second = _jobs.TakeTurnAsync(CancellationToken.None);
        Assert.False(second.IsCompleted);

        first.Dispose();
        first.Dispose(); // gives back one turn, not two

        using var held = await second;
        Assert.False(_jobs.TakeTurnAsync(CancellationToken.None).IsCompleted);
    }

    [Fact]
    public async Task QueuedJob_WaitsForItsTurn()
    {
        var importer = new FakeRecipeImporter();
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        await using var provider = services.BuildServiceProvider();
        using var worker = new ImportJobWorker(
            _jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        var turn = await _jobs.TakeTurnAsync(CancellationToken.None);
        var job = _jobs.EnqueueReevaluate();

        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(200);
        Assert.Equal(ImportJobState.Queued, _jobs.Find(job.Id)!.State);

        turn.Dispose();
        await WaitUntilAsync(() => _jobs.Find(job.Id)!.IsFinished);
        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(1, importer.ReevaluateCallCount);
    }

    [Fact]
    public async Task DemoHousehold_WaitsForItsTurnAndGivesItBack()
    {
        if (!File.Exists("/bin/false"))
        {
            return; // stands in for Python: the setup fails right after it started
        }

        var log = new Messages();
        var home = new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);
        using var demo = new AgentDemoHousehold(
            new HouseholdRegistry(home),
            _jobs,
            Options.Create(new RecipeImportOptions { PythonPath = "/bin/false", WorkingDirectory = _dir }),
            Options.Create(new AgentDemoOptions { Enabled = true, DelaySeconds = 0 }),
            new Env(),
            TimeProvider.System,
            log);
        var turn = await _jobs.TakeTurnAsync(CancellationToken.None);

        await demo.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => Directory.Exists(AgentDemoHousehold.DirectoryOf(home.Folder)));
        await Task.Delay(200);
        Assert.False(demo.ExecuteTask!.IsCompleted);

        turn.Dispose();
        await demo.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Contains("exit 1", Assert.Single(log.All), StringComparison.Ordinal);
        using var next = await _jobs.TakeTurnAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));
    }

    private static async Task WaitUntilAsync(Func<bool> done)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!done())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private sealed class Env : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "DAOlicious.Web";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Messages : ILogger<AgentDemoHousehold>
    {
        public List<string> All { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            All.Add(formatter(state, exception));
    }
}
