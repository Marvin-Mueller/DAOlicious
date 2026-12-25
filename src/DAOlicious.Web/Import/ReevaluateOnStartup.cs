using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// After the app started, queues one <see cref="ImportJobKind.Reevaluate"/> job: the ingest
/// re-rates the recipes rated with older rules (an update changed the knowledge base,
/// scorer or parser) from their stored lines. This replaced the "Re-rate all" button
/// (docs/product/rejected.md); a single outdated recipe can still be fetched again
/// from its page.
///
/// The runtime itself still never rates: this only starts the Python ingest in the
/// background, through the same one-at-a-time queue as imports (CLAUDE.md, ADR 0001).
/// When nothing changed the ingest finds no outdated row and ends after one query.
/// </summary>
public sealed partial class ReevaluateOnStartup(
    IImportJobScheduler jobs,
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

        _ = Queue();
    }

    /// <summary>
    /// Queues the job and returns it; also without any recipe, because the job stores the
    /// culinary journey's own recipes (docs/features/journey.md) on a new install.
    /// </summary>
    public ImportJob Queue()
    {
        var job = jobs.EnqueueReevaluate();
        LogQueued(logger, job.Id);
        return job;
    }
}
