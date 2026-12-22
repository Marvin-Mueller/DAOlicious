using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Pwa;

/// <summary>
/// Live pages (ADR 0089): one Server-Sent Events stream for every page that only carries the
/// household's <see cref="DataStamp"/>. A page refreshes itself in place when the stamp differs
/// from the one it was rendered with. No data on the wire, no websockets, no Blazor circuit;
/// behind the sign-in like every page.
/// </summary>
public static class LiveEndpoints
{
    /// <summary>Path of the stream.</summary>
    public const string LivePath = "/live";

    /// <summary>Event type of the keep-alive; <c>EventSource.onmessage</c> ignores it.</summary>
    public const string PingEvent = "ping";

    /// <summary>A comment-free ping well below common proxy idle timeouts (Fly: 60 s).</summary>
    internal static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(25);

    /// <summary>
    /// A stream ends after this long and the browser reconnects (a fresh request every few
    /// minutes keeps proxies happy). This alone does not let the Fly machine stop: the page
    /// closes the stream itself after 10 minutes without use (<c>js/app.js</c>, <c>armLive</c>).
    /// </summary>
    internal static readonly TimeSpan MaxStream = TimeSpan.FromMinutes(5);

    /// <summary>Maps the live route.</summary>
    public static IEndpointRouteBuilder MapLiveEndpoints(this IEndpointRouteBuilder app)
    {
        // Shopping lists left open during the deploy of ADR 0089 still ask for the old address.
        foreach (var path in (string[])[LivePath, "/shopping/live"])
        {
            _ = app.MapGet(path, (HouseholdFolder household, TimeProvider time, IHostApplicationLifetime lifetime, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                // Open pages must not hold up a shutdown (deploys): end the stream when the app stops.
                var cancel = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, lifetime.ApplicationStopping);
                ctx.Response.RegisterForDispose(cancel);
                return TypedResults.ServerSentEvents(Stamps(DataStamp.Reader(ctx), household.Stamp, time, cancel.Token));
            });
        }

        return app;
    }

    /// <summary>
    /// The current stamp at once, then each new one; pings in between. What raises no signal
    /// (the recipe DB written by an import, midnight) is noticed with the next ping.
    /// </summary>
    internal static async IAsyncEnumerable<SseItem<string>> Stamps(
        Func<string> current, HouseholdStamp signal, TimeProvider time, [EnumeratorCancellation] CancellationToken cancel)
    {
        var end = time.GetUtcNow() + MaxStream;
        // Take the signal before reading the stamp: a write in between then wakes us at once
        // instead of being noticed only at the next ping.
        var changed = signal.WaitForChangeAsync(cancel);
        var sent = current();
        yield return new SseItem<string>(sent) { ReconnectionInterval = TimeSpan.FromSeconds(3) };

        while (true)
        {
            var left = end - time.GetUtcNow();
            if (left <= TimeSpan.Zero)
            {
                yield break;
            }

            var woke = await Wait(changed, left < PingInterval ? left : PingInterval, time).ConfigureAwait(false);
            if (woke == Wake.Cancelled)
            {
                yield break; // client gone or app stopping
            }

            if (woke == Wake.Changed)
            {
                // Only a fired signal is replaced: a pending one stays attached, so idle streams
                // do not pile up waiters between writes.
                changed = signal.WaitForChangeAsync(cancel);
            }

            var now = current();
            if (now != sent)
            {
                sent = now;
                yield return new SseItem<string>(now);
            }
            else
            {
                yield return new SseItem<string>("", PingEvent);
            }
        }
    }

    private enum Wake { Changed = 0, Ping = 1, Cancelled = 2 }

    private static async Task<Wake> Wait(Task changed, TimeSpan timeout, TimeProvider time)
    {
        try
        {
            await changed.WaitAsync(timeout, time).ConfigureAwait(false);
            return Wake.Changed;
        }
        catch (TimeoutException)
        {
            return Wake.Ping;
        }
        catch (OperationCanceledException)
        {
            return Wake.Cancelled;
        }
    }
}
