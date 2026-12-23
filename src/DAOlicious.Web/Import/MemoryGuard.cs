using System.Globalization;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Stops an ingest process before the machine runs out of memory. The single small machine
/// has no swap, and Linux does not end a process in time: it first drops the
/// program code of the web app and reads it back from disk on every step, so the app answers
/// nobody for minutes (ADR 0003). A failed import is the smaller harm.
/// </summary>
internal sealed class MemoryGuard(Func<long?> availableBytes, TimeSpan interval)
{
    /// <summary>What the person reads about a run stopped by the guard.</summary>
    internal static TextRef StoppedText { get; } = new TextRef("Import.Error.Memory");

    /// <summary>Below this the web app's own code no longer stays in memory.</summary>
    internal const long MinAvailableBytes = 32L * 1024 * 1024;

    /// <summary>Below this there is no time for a second reading.</summary>
    internal const long CriticalBytes = 20L * 1024 * 1024;

    /// <summary>Low this many times in a row: a short peak that passes by itself stops nothing.</summary>
    internal const int LowReadings = 3;

    /// <summary>The guard for the machine the app runs on; without Linux's <c>/proc</c> it never fires.</summary>
    public static MemoryGuard ForMachine { get; } = new(ReadAvailable, TimeSpan.FromMilliseconds(500));

    /// <summary>Returns true once memory stayed low, false when <paramref name="ct"/> ended the watch.</summary>
    public async Task<bool> WaitUntilLowAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(interval);
        var low = 0;
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                var available = availableBytes();
                low = available < MinAvailableBytes ? low + 1 : 0;
                if (low >= LowReadings || available < CriticalBytes)
                {
                    return true;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The process ended first.
        }

        return false;
    }

    /// <summary>
    /// Cancels <paramref name="run"/> once memory stayed low, until the watch is disposed.
    /// Dispose it before <paramref name="run"/>.
    /// </summary>
    public MemoryWatch Watch(CancellationTokenSource run) => new(this, run);

    /// <summary>The <c>MemAvailable</c> line of <c>/proc/meminfo</c> in bytes, or null.</summary>
    internal static long? ParseAvailable(IEnumerable<string> meminfo) =>
        meminfo.FirstOrDefault(static l => l.StartsWith("MemAvailable:", StringComparison.Ordinal)) is { } line
        && line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, var kib, ..]
        && long.TryParse(kib, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value * 1024
            : null;

    internal static long? ReadAvailable()
    {
        try
        {
            return ParseAvailable(File.ReadLines("/proc/meminfo"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>The watch over one ingest process (<see cref="MemoryGuard.Watch"/>).</summary>
internal sealed class MemoryWatch : IAsyncDisposable
{
    private readonly CancellationTokenSource _ended = new();
    private readonly Task _watching;
    private volatile bool _stopped;

    public MemoryWatch(MemoryGuard guard, CancellationTokenSource run)
    {
        _watching = WatchAsync(guard, run);
    }

    /// <summary>True when the run was cancelled because memory ran out.</summary>
    public bool Stopped => _stopped;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _ended.CancelAsync().ConfigureAwait(false);
        await _watching.ConfigureAwait(false);
        _ended.Dispose();
    }

    private async Task WatchAsync(MemoryGuard guard, CancellationTokenSource run)
    {
        if (await guard.WaitUntilLowAsync(_ended.Token).ConfigureAwait(false))
        {
            _stopped = true;
            await run.CancelAsync().ConfigureAwait(false);
        }
    }
}
