using System.Diagnostics;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Server time of the last page requests, per area (first path segment), in memory only.
/// <c>/ops/status</c> reports median, 95th percentile and slowest per area, so the scheduled
/// ops check can tell "the app feels slow" from numbers instead of guesses. Holds no user
/// data: only the area, the duration and the time. Lost on restart, on purpose.
/// </summary>
public sealed class RequestTimings(TimeProvider time)
{
    /// <summary>Requests kept per area.</summary>
    public const int PerArea = 100;

    /// <summary>A request at least this slow is also listed on its own.</summary>
    public static readonly TimeSpan SlowThreshold = TimeSpan.FromSeconds(1);

    private const int SlowKept = 10;

    /// <summary>Bounds the memory when something probes many made-up paths.</summary>
    private const int MaxAreas = 40;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Queue<double>> _areas = [with(StringComparer.Ordinal)];
    private readonly Queue<SlowRequest> _slow = [];

    /// <summary>
    /// When the last page request finished, or null since the start. The deploy waits for a
    /// quiet moment by this, so a restart does not land in the middle of use.
    /// </summary>
    public DateTimeOffset? LastRequestAt
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }

        private set;
    }

    /// <summary>
    /// The area a request belongs to, or null when it is not worth timing: static files,
    /// the health probe and the ops endpoints themselves.
    /// </summary>
    public static string? AreaOf(PathString path)
    {
        var value = path.Value ?? "/";
        if (value is "" or "/")
        {
            return "/";
        }

        var segment = value.AsSpan(1);
        var end = segment.IndexOf('/');
#pragma warning disable CA1308 // Paths are shown lowercase, as the app's routes are written
        var first = (end < 0 ? segment : segment[..end]).ToString().ToLowerInvariant();
#pragma warning restore CA1308
        return first.Length == 0
            || first.Contains('.', StringComparison.Ordinal)
            || first.StartsWith('_', StringComparison.Ordinal)
            || first is "healthz" or "ops" or "recipe-images" or "recipe-photos" or "fonts" or "css" or "js" or "lib" or "icons"
            ? null
            : "/" + first;
    }

    /// <summary>Records one finished request.</summary>
    /// <param name="area">The request's area.</param>
    /// <param name="duration">Server time.</param>
    /// <param name="status">Response status.</param>
    /// <param name="byPerson">False for automated checks (agent key, ADR 0038): timed, but no use the deploy waits for.</param>
    public void Record(string area, TimeSpan duration, int status, bool byPerson = true)
    {
        ArgumentNullException.ThrowIfNull(area);
        var ms = duration.TotalMilliseconds;
        lock (_gate)
        {
            if (byPerson && IsUse(area, status))
            {
                LastRequestAt = time.GetUtcNow();
            }

            if (!_areas.TryGetValue(area, out var queue))
            {
                if (_areas.Count >= MaxAreas)
                {
                    return;
                }

                queue = new Queue<double>(PerArea);
                _areas[area] = queue;
            }

            if (queue.Count == PerArea)
            {
                _ = queue.Dequeue();
            }

            queue.Enqueue(ms);

            if (duration >= SlowThreshold)
            {
                if (_slow.Count == SlowKept)
                {
                    _ = _slow.Dequeue();
                }

                _slow.Enqueue(new SlowRequest(time.GetUtcNow(), area, status, (long)ms));
            }
        }
    }

    /// <summary>
    /// Notes use without timing: a live stream (Server-Sent Events) stays open for as long as
    /// the page does, so its duration says nothing about how fast the app answers.
    /// </summary>
    /// <param name="area">The request's area.</param>
    /// <param name="status">Response status.</param>
    /// <param name="byPerson">False for automated checks (agent key, ADR 0038).</param>
    public void MarkUse(string area, int status, bool byPerson = true)
    {
        ArgumentNullException.ThrowIfNull(area);
        if (!byPerson || !IsUse(area, status))
        {
            return;
        }

        lock (_gate)
        {
            LastRequestAt = time.GetUtcNow();
        }
    }

    /// <summary>True for a Server-Sent Events stream, which <see cref="MarkUse"/> handles.</summary>
    public static bool IsStream(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return response.ContentType?.StartsWith("text/event-stream", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// Someone using the app: a page that answered (or a form post that redirected), not
    /// the sign-in page or a redirect to it, which bots and probes produce as well.
    /// </summary>
    private static bool IsUse(string area, int status) =>
        area is not ("/sign-in" or "/invite") && (status is >= 200 and < 300 || status == StatusCodes.Status303SeeOther);

    /// <summary>Per area, the slowest (by 95th percentile) first.</summary>
    public IReadOnlyList<AreaStats> Areas()
    {
        lock (_gate)
        {
            return [.. _areas
                .Select(a => Stats(a.Key, a.Value))
                .OrderByDescending(s => s.P95Ms)
                .ThenBy(s => s.Area, StringComparer.Ordinal)];
        }
    }

    /// <summary>The last requests over <see cref="SlowThreshold"/>, newest first.</summary>
    public IReadOnlyList<SlowRequest> Slow()
    {
        lock (_gate)
        {
            return [.. _slow.Reverse()];
        }
    }

    private static AreaStats Stats(string area, Queue<double> values)
    {
        var sorted = values.Order().ToArray();
        return new AreaStats(area, sorted.Length, Percentile(sorted, 0.5), Percentile(sorted, 0.95), (long)sorted[^1]);
    }

    private static long Percentile(double[] sorted, double p) =>
        (long)sorted[Math.Clamp((int)Math.Ceiling(p * sorted.Length) - 1, 0, sorted.Length - 1)];
}

/// <summary>One request that took at least <see cref="RequestTimings.SlowThreshold"/>.</summary>
public sealed record SlowRequest(DateTimeOffset Time, string Area, int Status, long Milliseconds);

/// <summary>Server time of the last requests of one page area.</summary>
public sealed record AreaStats(string Area, int Count, long MedianMs, long P95Ms, long MaxMs);

/// <summary>
/// Times every page request into <see cref="RequestTimings"/> and counts it in
/// <see cref="UsageCounters"/>; live streams (<c>/live</c>)
/// count as use but not as server time. A page that had to wait for the machine to wake says
/// so to the browser (<see cref="MachineWake"/>).
/// </summary>
public static class RequestTimingMiddleware
{
    /// <summary>Adds the timing as early as possible, so it covers the whole pipeline.</summary>
    public static IApplicationBuilder UseRequestTimings(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var timings = app.ApplicationServices.GetRequiredService<RequestTimings>();
        var usage = app.ApplicationServices.GetRequiredService<UsageCounters>();
        var wake = app.ApplicationServices.GetRequiredService<MachineWake>();
        _ = app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(usage.Flush);
        return app.Use(async (context, next) =>
        {
            var area = RequestTimings.AreaOf(context.Request.Path);
            var cold = wake.Arrives(context.Request);
            if (area is null)
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            // Only now is it known who asked and whether a page came of it.
            context.Response.OnStarting(() =>
            {
                if (UsageCounting.IsOpenedPage(context, area))
                {
                    wake.PageOpened();
                    if (cold)
                    {
                        context.Response.Headers["Server-Timing"] = MachineWake.Mark;
                    }
                }

                return Task.CompletedTask;
            });

            var start = Stopwatch.GetTimestamp();
            try
            {
                await next(context).ConfigureAwait(false);
            }
            finally
            {
                var byPerson = !Security.AgentAccessMiddleware.IsAgent(context);
                UsageCounting.Count(usage, context, area, byPerson);
                if (RequestTimings.IsStream(context.Response))
                {
                    timings.MarkUse(area, context.Response.StatusCode, byPerson);
                }
                else
                {
                    timings.Record(area, Stopwatch.GetElapsedTime(start), context.Response.StatusCode, byPerson);
                }
            }
        });
    }
}
