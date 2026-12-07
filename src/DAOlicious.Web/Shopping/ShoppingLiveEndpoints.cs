using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Live shopping list (plan <c>docs/plans/auto-2026-12-07-shopping-live.md</c>): a Server-Sent
/// Events stream that only carries the list's version. The page reloads itself in place when
/// the version differs from the one it was rendered with. No list data on the wire, no
/// websockets, no Blazor circuit; behind the site password like every page.
/// </summary>
public static class ShoppingLiveEndpoints
{
    /// <summary>Path of the stream.</summary>
    public const string LivePath = "/einkauf/live";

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
    public static IEndpointRouteBuilder MapShoppingLiveEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(LivePath, (ShoppingListStore list, TimeProvider time, IHostApplicationLifetime lifetime, HttpContext ctx) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            // Open lists must not hold up a shutdown (deploys): end the stream when the app stops.
            var cancel = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, lifetime.ApplicationStopping);
            ctx.Response.RegisterForDispose(cancel);
            return TypedResults.ServerSentEvents(Versions(list, time, cancel.Token));
        });
        return app;
    }

    /// <summary>The current version at once, then each new version; pings in between.</summary>
    internal static async IAsyncEnumerable<SseItem<string>> Versions(
        ShoppingListStore list, TimeProvider time, [EnumeratorCancellation] CancellationToken cancel)
    {
        var end = time.GetUtcNow() + MaxStream;
        // Take the signal before reading the version: a write in between then wakes us at once
        // instead of being noticed only at the next ping.
        var changed = list.WaitForChangeAsync(cancel);
        var sent = list.Version;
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
                changed = list.WaitForChangeAsync(cancel);
            }

            var now = list.Version;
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
