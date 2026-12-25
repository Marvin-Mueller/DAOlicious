using System.Text.Json;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Remembers how little memory the machine had left in each of the last 24 hours. An import
/// needs its memory for seconds, so the scheduled checks would never see it from the current
/// value; the lowest one warns before the app hangs (ADR 0009). Kept on the data volume,
/// because several deploys a day would forget it.
/// </summary>
/// <param name="filePath">The JSON file; a missing or broken file starts empty.</param>
/// <param name="availableBytes">Reads the available memory, null where the system does not say.</param>
/// <param name="use">Reads what holds the memory. Only asked for a low under the warning mark, it looks at every process.</param>
/// <param name="time">Clock for the hour of a reading.</param>
public sealed class MemoryLows(string filePath, Func<long?> availableBytes, Func<MemoryUse> use, TimeProvider time) : BackgroundService
{
    /// <summary>Below this a warning is due: twice what <see cref="MemoryGuard"/> stops an import at.</summary>
    public const long WarnBelowBytes = 2 * MemoryGuard.MinAvailableBytes;

    /// <summary>A new low is only stored when it is this much lower, so a slow decline does not write every second.</summary>
    private const long WorthStoring = 4L * 1024 * 1024;

    /// <summary>While memory stays low, its time is stored this often.</summary>
    private static readonly TimeSpan WarningStep = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Kept = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _gate = new();
    private readonly List<HourLow> _hours = OpsJsonFile.Read<List<HourLow>>(filePath, Json) ?? [];

    /// <summary>The lowest reading of the last 24 hours, or null before the first one.</summary>
    public long? Lowest()
    {
        lock (_gate)
        {
            DropOld();
            return _hours.Count == 0 ? null : _hours.Min(static h => h.Bytes);
        }
    }

    /// <summary>When memory was last under <see cref="WarnBelowBytes"/> in the last 24 hours, or null.</summary>
    public DateTimeOffset? LastWarningAt()
    {
        lock (_gate)
        {
            DropOld();
            return _hours.Max(static h => h.WarningAt);
        }
    }

    /// <summary>
    /// The lowest moment of each hour that went under <see cref="WarnBelowBytes"/>, newest first,
    /// with what held the memory then.
    /// </summary>
    public IReadOnlyList<MemoryLow> Warnings()
    {
        lock (_gate)
        {
            DropOld();
            return
            [
                .. _hours
                    .Where(static h => h.Bytes < WarnBelowBytes)
                    .OrderByDescending(static h => h.Hour)
                    .Select(static h => new MemoryLow(h.LowestAt, h.Bytes, h.Use)),
            ];
        }
    }

    /// <summary>Takes one reading.</summary>
    public void Read()
    {
        if (availableBytes() is not { } bytes)
        {
            return;
        }

        lock (_gate)
        {
            DropOld();
            var now = time.GetUtcNow();
            var hour = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerHour));
            var at = _hours.FindIndex(h => h.Hour == hour);
            var known = at < 0 ? new HourLow(hour, long.MaxValue, null) : _hours[at];
            var warns = bytes < WarnBelowBytes && !(now - known.WarningAt < WarningStep);
            if (!warns && bytes > known.Bytes - WorthStoring)
            {
                return;
            }

            var next = known with { WarningAt = warns ? now : known.WarningAt };
            if (bytes < known.Bytes)
            {
                next = next with { Bytes = bytes, LowestAt = now, Use = bytes < WarnBelowBytes ? use() : null };
            }

            if (at < 0)
            {
                _hours.Add(next);
            }
            else
            {
                _hours[at] = next;
            }

            _ = OpsJsonFile.Write(filePath, _hours, Json);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                Read();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            // The app stops.
        }
    }

    private void DropOld() => _ = _hours.RemoveAll(h => time.GetUtcNow() - h.Hour > Kept);

    /// <summary>The last two are missing in files written before they were stored.</summary>
    private sealed record HourLow(
        DateTimeOffset Hour, long Bytes, DateTimeOffset? WarningAt, DateTimeOffset? LowestAt = null, MemoryUse? Use = null);
}

/// <summary>One low under the warning mark (<see cref="MemoryLows.Warnings"/>).</summary>
/// <param name="At">Null for a low stored by an older version, like <paramref name="Use"/>.</param>
/// <param name="AvailableBytes">What was left.</param>
/// <param name="Use">What held the rest.</param>
public sealed record MemoryLow(DateTimeOffset? At, long AvailableBytes, MemoryUse? Use);
