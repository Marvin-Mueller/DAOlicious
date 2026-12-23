using System.Globalization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Stops an ingest process before the machine runs out of memory. The single small machine
/// has no swap, and Linux does not end a process in time: it first drops the
/// program code of the web app and reads it back from disk on every step, so the app answers
/// nobody for minutes (ADR 0003). A failed import is the smaller harm.
/// </summary>
internal sealed class MemoryGuard(Func<long?> availableBytes, TimeSpan interval)
{
    /// <summary>Below this the web app's own code no longer stays in memory.</summary>
    internal const long MinAvailableBytes = 32L * 1024 * 1024;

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
                low = availableBytes() < MinAvailableBytes ? low + 1 : 0;
                if (low >= LowReadings)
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

    /// <summary>Calls <paramref name="stop"/> once memory stayed low; true when it did.</summary>
    public async Task<bool> StopWhenLowAsync(Func<Task> stop, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (!await WaitUntilLowAsync(ct).ConfigureAwait(false))
        {
            return false;
        }

        await stop().ConfigureAwait(false);
        return true;
    }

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
