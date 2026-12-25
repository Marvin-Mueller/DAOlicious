using DAOlicious.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Import;

/// <summary>
/// Queues one <see cref="ImportJobKind.Discover"/> job per night (ADR 0094), through the same
/// one-at-a-time queue as imports. The small machine sleeps without requests, so a night it slept
/// through is made up for when it next wakes. Whether a day is done is kept in the recipe DB by
/// the ingest: after a restart the job runs once more and ends after a few queries.
/// </summary>
public sealed partial class DiscoverNightly(
    IImportJobScheduler jobs,
    IServiceScopeFactory scopeFactory,
    IOptions<RecipeImportOptions> options,
    TimeProvider time,
    TimeZoneInfo zone,
    ILogger<DiscoverNightly> logger) : BackgroundService
{
    /// <summary>From this local hour on, when nobody cooks and the portal is quiet.</summary>
    internal const int FromHour = 3;

    /// <summary>Tries per day: a portal out of reach is left alone after that. A search that gave way to an import counts too.</summary>
    internal const int MaxTries = 3;

    /// <summary>Time between two tries.</summary>
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    private DateOnly _day;
    private int _tries;
    private ImportJob? _last;

    [LoggerMessage(Level = LogLevel.Information, Message = "Looking for new recipes (job {JobId})")]
    private static partial void LogQueued(ILogger logger, Guid jobId);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.DiscoverRecipes)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                _ = TryQueue();
            }
        }
        catch (OperationCanceledException)
        {
            // The app stops.
        }
    }

    /// <summary>Queues tonight's search when it is due; returns the job, or null.</summary>
    internal ImportJob? TryQueue()
    {
        var now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
        var today = DateOnly.FromDateTime(now.DateTime);
        if (_day != today)
        {
            (_day, _tries, _last) = (today, 0, null);
        }

        if (now.Hour < FromHour || !MayTryAgain() || !HasRecipes())
        {
            return null;
        }

        _tries++;
        _last = jobs.EnqueueDiscover(today);
        LogQueued(logger, _last.Id);
        return _last;
    }

    /// <summary>Nothing tried yet today, or the last try failed a while ago.</summary>
    private bool MayTryAgain() =>
        _last is null
        || (_tries < MaxTries
            && jobs.Find(_last.Id) is { State: ImportJobState.Failed, FinishedAt: { } finished }
            && time.GetUtcNow() - finished >= RetryAfter);

    private bool HasRecipes()
    {
        using var scope = scopeFactory.CreateScope();
        try
        {
            return scope.ServiceProvider.GetRequiredService<IRecipeQuery>().Query(new RecipeFilter(HideRed: false)).Count > 0;
        }
        catch (SqliteException)
        {
            return false; // no database yet
        }
    }
}
