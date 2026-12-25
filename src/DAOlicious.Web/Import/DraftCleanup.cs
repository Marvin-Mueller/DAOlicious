using DAOlicious.Web.Household;

namespace DAOlicious.Web.Import;

/// <summary>
/// Deletes expired drafts and scanned photos (<see cref="DraftStore.RemoveExpired"/>) of every household,
/// also of one that never starts another draft. The small machine sleeps without requests, so it
/// looks once at the start and then every hour while the app is awake.
/// </summary>
public sealed partial class DraftCleanup(HouseholdRegistry households, TimeProvider time, ILogger<DraftCleanup> logger) : BackgroundService
{
    internal static readonly TimeSpan Every = TimeSpan.FromHours(1);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Expired drafts of household {Household} could not be deleted; the next round tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception, string household);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, time);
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

    /// <summary>One round through all households, the agent's demo household included.</summary>
    internal void RunOnce()
    {
        foreach (var household in households.Kept.Concat(households.Demo is { } demo ? [demo] : []))
        {
            try
            {
                household.Drafts.RemoveExpired();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogFailed(logger, ex, household.Id);
            }
        }
    }
}
