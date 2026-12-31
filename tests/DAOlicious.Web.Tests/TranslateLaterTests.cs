using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DAOlicious.Web.Tests;

/// <summary>Whoever adds a recipe gets it as soon as it is rated; its other languages follow (ADR 0095).</summary>
public sealed class TranslateLaterTests
{
    private readonly ImportJobScheduler _jobs = new(TimeProvider.System);

    private async Task RunAsync(IRecipeImporter importer, ImportJob job)
    {
        var services = new ServiceCollection();
        _ = services.AddScoped(_ => importer);
        await using var provider = services.BuildServiceProvider();
        using var worker = new ImportJobWorker(_jobs, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<ImportJobWorker>.Instance);
        await worker.RunJobAsync(job.Id, CancellationToken.None);
    }

    private List<ImportJob> Waiting => [.. _jobs.Recent(10).Where(static j => j is { Kind: ImportJobKind.Translate, State: ImportJobState.Queued })];

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task AnImportThatLeftTheTranslation_QueuesIt(bool untranslated, int expected)
    {
        var importer = new BlockingImporter();
        importer.Release(ImportOutcome.Success(new TextRef("Import.Done"), "suppe", untranslated));
        var job = _jobs.EnqueueRecipe(TestData.ValidUrl);

        await RunAsync(importer, job);

        Assert.Equal(ImportJobState.Succeeded, _jobs.Find(job.Id)!.State);
        Assert.Equal(expected, Waiting.Count);
    }

    [Fact]
    public async Task Translating_GivesWayToAnImport_AndGoesOnBehindIt()
    {
        var importer = new Translating();
        var running = RunAsync(importer, _jobs.EnqueueTranslate());
        await importer.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));

        _ = _jobs.EnqueueRecipe(TestData.ValidUrl);
        await running.WaitAsync(TimeSpan.FromSeconds(30));

        _ = Assert.Single(Waiting);
    }

    [Theory]
    [InlineData("  OK      suppe\nTranslation: later\n", true)]
    [InlineData("  OK      suppe\n", false)]
    [InlineData(null, false)]
    public void ThePipelineSaysWhetherItLeftTheTranslation(string? stdout, bool expected) =>
        Assert.Equal(expected, RecipeImportHelper.LeftTranslation(stdout));

    /// <summary>Translates until it is stopped.</summary>
    private sealed class Translating : IRecipeImporter
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ImportOutcome> TranslateAsync(CancellationToken ct)
        {
            _ = Started.TrySetResult();
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = ct.Register(stopped.SetResult);
            await stopped.Task;
            return ImportOutcome.Failed("stopped");
        }

        public Task<ImportOutcome> ImportAsync(string url, string? householdId, IProgress<ImportProgress>? progress, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ReevaluateAsync(IProgress<ImportProgress>? progress, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ExtractDraftAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> SaveDraftAsync(string draftFile, string? householdId, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ImportProductAsync(string barcode, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> ReadMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportOutcome> RateMenuAsync(string draftFolder, CancellationToken ct) => throw new NotSupportedException();
    }
}
