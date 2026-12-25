using DAOlicious.Web.Import;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>Tests for re-rating outdated recipes after the app started.</summary>
public sealed class ReevaluateOnStartupTests
{
    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "DAOlicious.Web";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (ImportJobScheduler Jobs, ReevaluateOnStartup Service) Create(
        string environment = "Production", bool? configured = null)
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);
        var service = new ReevaluateOnStartup(
            jobs,
            Options.Create(new RecipeImportOptions { ReevaluateOnStartup = configured, ReevaluateDelaySeconds = 0 }),
            new Env(environment),
            TimeProvider.System,
            NullLogger<ReevaluateOnStartup>.Instance);
        return (jobs, service);
    }

    [Fact]
    public void Enabled_ByDefaultOnlyInProduction()
    {
        Assert.True(Create("Production").Service.Enabled);
        Assert.False(Create("Development").Service.Enabled);
        Assert.True(Create("Development", configured: true).Service.Enabled);
        Assert.False(Create("Production", configured: false).Service.Enabled);
    }

    [Fact]
    public void Queue_WithoutAnyRecipe_QueuesOneReevaluateJob()
    {
        // A new install: the job stores the culinary journey's recipes.
        var (jobs, service) = Create();

        var job = service.Queue();

        Assert.Equal(ImportJobKind.Reevaluate, job.Kind);
        Assert.Equal(job.Id, service.Queue().Id); // no second job while one is queued
        _ = Assert.Single(jobs.Recent(5));
    }

    [Fact]
    public async Task Start_InProduction_QueuesAfterDelay()
    {
        var (jobs, service) = Create();

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;

        Assert.Equal(ImportJobKind.Reevaluate, Assert.Single(jobs.Recent(5)).Kind);
    }

    [Fact]
    public async Task Start_InDevelopment_QueuesNothing()
    {
        var (jobs, service) = Create(environment: "Development");

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!;

        Assert.Empty(jobs.Recent(5));
    }

    [Fact]
    public async Task Worker_RunsReevaluateThroughTheImporter()
    {
        var importer = new FakeRecipeImporter();
        var services = new ServiceCollection();
        _ = services.AddScoped<IRecipeImporter>(_ => importer);
        var jobs = new ImportJobScheduler(TimeProvider.System);
        using var worker = new ImportJobWorker(
            jobs, services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ImportJobWorker>.Instance);
        var job = jobs.EnqueueReevaluate();

        await worker.RunJobAsync(job.Id, CancellationToken.None);

        Assert.Equal(ImportJobState.Succeeded, jobs.Find(job.Id)!.State);
        Assert.Equal(1, importer.ReevaluateCallCount);
    }

    [Fact]
    public void ReevaluateArguments_CallTheRerateModule() =>
        Assert.Equal(
            ["-m", "daolicious_ingest.rerate", "--db", "/data/recipes.db"],
            PythonRecipeImporter.BuildReevaluateArgumentList("/data/recipes.db"));

    [Fact]
    public void Defaults_WaitAMinuteAfterStart() =>
        Assert.Equal(60, new RecipeImportOptions().ReevaluateDelaySeconds);

    [Fact]
    public void BackgroundJob_RunsBelowTheWebAppsPriority()
    {
        if (!OperatingSystem.IsLinux())
        {
            return; // the live machine runs Linux; nice values differ elsewhere
        }

        using var process = System.Diagnostics.Process.Start("sleep", "5");
        try
        {
            PythonRecipeImporter.LowerPriority(process);
            process.Refresh();
            Assert.Equal(System.Diagnostics.ProcessPriorityClass.BelowNormal, process.PriorityClass);
        }
        finally
        {
            process.Kill();
        }
    }
}
