using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>The import queue and the demo setup never run an ingest process at the same time (ADR 0003).</summary>
public sealed class IngestTurnTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("ingest-turn").FullName;
    private readonly ImportJobScheduler _jobs = new(TimeProvider.System);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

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
        var home = Home();
        using var demo = Demo(home, "/bin/false", log, static () => null);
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

    [Theory]
    [InlineData(1, 2)] // memory is free again: the second attempt runs to its end
    [InlineData(AgentDemoHousehold.MaxAttempts, AgentDemoHousehold.MaxAttempts)] // it stays low: no endless loop
    public async Task DemoHousehold_TriesAgainAfterAStopForLowMemory(int lowAttempts, int attempts)
    {
        if (OperatingSystem.IsWindows())
        {
            return; // needs a shell script in place of Python
        }

        // Hangs until the guard stops it, once memory is free again it fails by itself.
        var started = Path.Combine(_dir, "started");
        var python = Path.Combine(_dir, "python");
        await File.WriteAllTextAsync(
            python,
            $"#!/bin/sh\necho x >> '{started}'\n[ $(wc -l < '{started}') -gt {lowAttempts} ] && exit 7\nexec sleep 60\n");
        File.SetUnixFileMode(python, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var log = new Messages();
        using var demo = Demo(
            Home(),
            python,
            log,
            // Low only once this attempt has counted itself, however long its shell takes to start.
            () => log.All.Count < lowAttempts && File.Exists(started) && File.ReadAllLines(started).Length > log.All.Count
                ? 0
                : MemoryGuard.MinAvailableBytes);

        await demo.StartAsync(CancellationToken.None);
        await demo.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(attempts, (await File.ReadAllLinesAsync(started)).Length);
        Assert.Equal(lowAttempts, log.All.Count(static m => m.Contains("short of memory", StringComparison.Ordinal)));
        Assert.Equal(attempts > lowAttempts, log.All[^1].Contains("exit 7", StringComparison.Ordinal));
        using var next = await _jobs.TakeTurnAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task DemoHousehold_CopiesTheReadyMadeRecipes_WithoutPythonOrATurn()
    {
        var ready = Path.Combine(_dir, "ready-made");
        _ = Directory.CreateDirectory(Path.Combine(ready, "recipe-images"));
        await File.WriteAllTextAsync(Path.Combine(ready, "recipe-images", "a.jpg"), "photo");
        await File.WriteAllBytesAsync(Path.Combine(ready, "recipes.db"), []);
        var home = Home();
        using var demo = Demo(home, Path.Combine(_dir, "no-python"), new Messages(), () => MemoryGuard.MinAvailableBytes, ready);
        using var turn = await _jobs.TakeTurnAsync(CancellationToken.None);

        await demo.StartAsync(CancellationToken.None);
        await demo.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(30));

        var dir = AgentDemoHousehold.DirectoryOf(home.Folder);
        Assert.True(File.Exists(Path.Combine(dir, "recipes.db")));
        Assert.Equal("photo", await File.ReadAllTextAsync(Path.Combine(dir, "recipe-images", "a.jpg")));
    }

    private HouseholdStores Home() => new(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System);

    private AgentDemoHousehold Demo(HouseholdStores home, string python, Messages log, Func<long?> availableBytes, string? readyMade = null) =>
        new(
            new HouseholdRegistry(home),
            _jobs,
            Options.Create(new RecipeImportOptions { PythonPath = python, WorkingDirectory = _dir }),
            Options.Create(new AgentDemoOptions { Enabled = true, DelaySeconds = 0, ReadyMade = readyMade }),
            new Env(),
            TimeProvider.System,
            log)
        {
            Memory = new MemoryGuard(availableBytes, TimeSpan.FromMilliseconds(10)),
            RetryAfter = TimeSpan.Zero,
        };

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
