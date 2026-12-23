using System.Globalization;
using System.Text.Json;

namespace DAOlicious.Web.Operations;

/// <summary>
/// When the scheduled check and the backup of the private data repo last called. They stop
/// silently when GitHub no longer starts that repo's jobs, and nothing there can report it;
/// the watch in the code repo (<c>scripts/watch-live.py</c>) reads it here (ADR 0009).
/// </summary>
/// <param name="filePath">The JSON file on the data volume; a missing or broken file starts counting now.</param>
/// <param name="time">Clock for the calls.</param>
public sealed class OutsideChecks(string filePath, TimeProvider time)
{
    /// <summary>The check is due hourly, but GitHub leaves gaps of up to half a day.</summary>
    public static readonly TimeSpan CheckOverdueAfter = TimeSpan.FromHours(24);

    /// <summary>The backup is due daily and often starts hours late.</summary>
    public static readonly TimeSpan BackupOverdueAfter = TimeSpan.FromHours(36);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _gate = new();
    private Calls? _calls;

    /// <summary>Notes that the scheduled check called.</summary>
    public void CheckRan() => Note(static (calls, now) => calls with { Check = now });

    /// <summary>Notes that a backup was requested. Whether it arrived and restores, only the data repo's workflow knows.</summary>
    public void BackupRan() => Note(static (calls, now) => calls with { Backup = now });

    /// <summary>The last calls and whether the next ones are overdue.</summary>
    public OutsideCheckState State()
    {
        lock (_gate)
        {
            var calls = Known();
            var now = time.GetUtcNow();
            return new OutsideCheckState(
                calls.Check,
                calls.Backup,
                now - (calls.Check ?? calls.Since) > CheckOverdueAfter,
                now - (calls.Backup ?? calls.Since) > BackupOverdueAfter);
        }
    }

    private void Note(Func<Calls, DateTimeOffset, Calls> change)
    {
        lock (_gate)
        {
            _calls = change(Known(), time.GetUtcNow());
            _ = OpsJsonFile.Write(filePath, _calls, Json);
        }
    }

    private Calls Known()
    {
        if (_calls is null)
        {
            _calls = OpsJsonFile.Read<Calls>(filePath, Json);
            if (_calls is null)
            {
                _calls = new Calls(time.GetUtcNow(), null, null);
                _ = OpsJsonFile.Write(filePath, _calls, Json);
            }
        }

        return _calls;
    }

    /// <summary>
    /// When <c>deploy/watchdog.sh</c> restarted the app since <paramref name="since"/>, oldest first.
    /// One line each: "unix-seconds available-kB".
    /// </summary>
    public static IReadOnlyList<DateTimeOffset> RestartsSince(string logPath, DateTimeOffset since)
    {
        try
        {
            return File.Exists(logPath)
                ? [.. File.ReadLines(logPath)
                    .Select(static l => uint.TryParse(l.Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var at) ? at : 0)
                    .Where(at => at >= since.ToUnixTimeSeconds())
                    .Select(static at => DateTimeOffset.FromUnixTimeSeconds(at))]
                : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private sealed record Calls(DateTimeOffset Since, DateTimeOffset? Check, DateTimeOffset? Backup);
}

/// <summary>What <c>/ops/status</c> tells about the checks from outside.</summary>
/// <param name="LastCheckAt">Last run of the scheduled check, null when none was seen yet.</param>
/// <param name="LastBackupAt">Last request for a backup (not proof that it was stored), null when none was seen yet.</param>
/// <param name="CheckOverdue">No check for longer than GitHub's usual gaps.</param>
/// <param name="BackupOverdue">No request for a backup for longer than a late daily run explains.</param>
public sealed record OutsideCheckState(
    DateTimeOffset? LastCheckAt, DateTimeOffset? LastBackupAt, bool CheckOverdue, bool BackupOverdue);
