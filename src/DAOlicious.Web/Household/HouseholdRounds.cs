namespace DAOlicious.Web.Household;

/// <summary>
/// Work that looks after every household again and again, the agent's demo household included.
/// The small machine sleeps without requests, so it runs once at the start and then every
/// <paramref name="every"/> while the app is awake. A household whose files fail is tried again next round.
/// </summary>
/// <param name="households">All households.</param>
/// <param name="time">Clock.</param>
/// <param name="every">Time between two rounds.</param>
/// <param name="logger">Log for a household that failed.</param>
public abstract partial class HouseholdRounds(HouseholdRegistry households, TimeProvider time, TimeSpan every, ILogger logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "{Work} failed for household {Household}; the next round tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception, string work, string household);

    /// <summary>The work for one household.</summary>
    /// <param name="household">The household.</param>
    /// <param name="now">Now.</param>
    protected abstract void Run(HouseholdStores household, DateTimeOffset now);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(every, time);
        try
        {
            do
            {
                RunOnce();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            // The app stops.
        }
    }

    /// <summary>One round through all households.</summary>
    internal void RunOnce()
    {
        foreach (var household in households.Kept.Concat(households.Demo is { } demo ? [demo] : []))
        {
            try
            {
                Run(household, time.GetUtcNow());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogFailed(logger, ex, GetType().Name, household.Id);
            }
        }
    }
}
