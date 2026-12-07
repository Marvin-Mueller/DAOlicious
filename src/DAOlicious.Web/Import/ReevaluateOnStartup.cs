using DAOlicious.Data;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// After the app started, queues one <see cref="ImportJobKind.Reevaluate"/> job: the ingest
/// re-rates the recipes rated with older rules (an update changed the knowledge base,
/// scorer or parser) from their stored lines. Replaces pressing "Re-rate all" after
/// updates; that button stays as the manual way that also fetches the pages again.
///
/// The runtime itself still never rates: this only starts the Python ingest in the
/// background, through the same one-at-a-time queue as imports (CLAUDE.md, ADR 0001).
/// When nothing changed the ingest finds no outdated row and ends after one query.
/// </summary>
public sealed partial class ReevaluateOnStartup(
    IImportJobScheduler jobs,
    IServiceScopeFactory scopeFactory,
    IOptions<RecipeImportOptions> options,
    IHostEnvironment environment,
    TimeProvider time,
    ILogger<ReevaluateOnStartup> logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Re-rating outdated recipes after start (job {JobId})")]
    private static partial void LogQueued(ILogger logger, Guid jobId);

    /// <summary>True when the check runs: configured, or by default in production only.</summary>
    public bool Enabled => options.Value.ReevaluateOnStartup ?? environment.IsProduction();

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            var delay = TimeSpan.FromSeconds(Math.Max(0, options.Value.ReevaluateDelaySeconds));
            await Task.Delay(delay, time, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        _ = TryQueue();
    }

    /// <summary>Queues the job when there are recipes; returns it, or null.</summary>
    public ImportJob? TryQueue()
    {
        using var scope = scopeFactory.CreateScope();
        if (!RefreshEndpoints.HasRecipes(scope.ServiceProvider.GetRequiredService<IRecipeQuery>()))
        {
            return null;
        }

        var job = jobs.EnqueueReevaluate();
        LogQueued(logger, job.Id);
        return job;
    }
}
