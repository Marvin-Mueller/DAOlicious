using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Security;

/// <summary>
/// Slows down guessing against the site password (/ops) and the Verdict API tokens.
/// After <see cref="MaxFailures"/> wrong attempts from one client within
/// <see cref="Window"/>, that client gets <c>429 Too Many Requests</c> until the
/// window ends, even with the right password. A successful login clears the count.
/// In memory only: a restart resets it, which is fine for one small machine.
/// </summary>
public sealed class LoginThrottle
{
    /// <summary>Wrong attempts allowed per client and window.</summary>
    public const int MaxFailures = 10;

    /// <summary>Length of the counting window, measured from the first failure.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private const int PruneThreshold = 1000;

    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>Creates the throttle with the given clock.</summary>
    public LoginThrottle(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    /// <summary>
    /// Seconds until <paramref name="client"/> may try again, or <c>null</c> when
    /// it is not blocked.
    /// </summary>
    public int? RetryAfterSeconds(string client)
    {
        if (!_entries.TryGetValue(client, out var entry))
        {
            return null;
        }

        var left = entry.Start + Window - _time.GetUtcNow();
        if (left <= TimeSpan.Zero)
        {
            _ = _entries.TryRemove(client, out _);
            return null;
        }

        return entry.Failures >= MaxFailures ? (int)Math.Ceiling(left.TotalSeconds) : null;
    }

    /// <summary>Counts one wrong attempt for <paramref name="client"/>.</summary>
    public void RecordFailure(string client)
    {
        var now = _time.GetUtcNow();
        _ = _entries.AddOrUpdate(
            client,
            _ => new Entry(now, 1),
            (_, e) => e.Start + Window <= now ? new Entry(now, 1) : e with { Failures = e.Failures + 1 });

        if (_entries.Count > PruneThreshold)
        {
            foreach (var (key, e) in _entries)
            {
                if (e.Start + Window <= now)
                {
                    _ = _entries.TryRemove(key, out _);
                }
            }
        }
    }

    /// <summary>Clears the count after a successful login.</summary>
    public void RecordSuccess(string client) => _ = _entries.TryRemove(client, out _);

    /// <summary>
    /// Identifies the caller. On Fly.io the edge proxy sets <c>Fly-Client-IP</c>;
    /// elsewhere the socket address is used.
    /// </summary>
    public static string ClientKey(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var fly = context.Request.Headers["Fly-Client-IP"].FirstOrDefault();
        return !string.IsNullOrWhiteSpace(fly)
            ? fly.Trim()
            : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private sealed record Entry(DateTimeOffset Start, int Failures);
}
