using System.Globalization;

namespace DAOlicious.Web.Operations;

/// <summary>
/// Tells which page loads had to wait for the machine: it suspends when idle (ADR 0003), and
/// after a deploy the first page is compiled while the person waits. Such a load says nothing
/// about the page itself, so <see cref="WebVitals"/> keeps it apart. While the machine is
/// awake Fly probes <c>/healthz</c> every minute, so a longer silence means it slept.
/// </summary>
public sealed class MachineWake(TimeProvider time)
{
    /// <summary>The <c>Server-Timing</c> entry a page answered by a waking machine carries.</summary>
    public const string Mark = "cold";

    /// <summary>When Fly's proxy took the request, in microseconds since 1970: <c>t=1766480000000000</c>.</summary>
    public const string ArrivalHeader = "X-Request-Start";

    /// <summary>Two missed health probes and a margin.</summary>
    public static readonly TimeSpan Silence = TimeSpan.FromSeconds(150);

    /// <summary>Requests this soon after the waking one waited for the same wake (a redirect, a second tab).</summary>
    public static readonly TimeSpan WakeWindow = TimeSpan.FromSeconds(10);

    /// <summary>The proxy's time is only believed this far ahead of the machine's own clock.</summary>
    private static readonly TimeSpan MaxClockLag = TimeSpan.FromDays(1);

    private readonly Lock _gate = new();
    private DateTimeOffset? _lastSeen;
    private DateTimeOffset _wokenAt;
    private bool _pageSeen;

    /// <summary>
    /// Notes a request. True when it is a page load that the machine had to wake up or start for.
    /// </summary>
    /// <param name="request">Any request, the health probe included.</param>
    /// <param name="isPage">Whether it asks for a page (<see cref="RequestTimings.AreaOf"/>).</param>
    public bool Arrives(HttpRequest request, bool isPage)
    {
        ArgumentNullException.ThrowIfNull(request);
        var at = ArrivalOf(request);
        lock (_gate)
        {
            if (_lastSeen is not { } last || at - last > Silence)
            {
                _wokenAt = at;
            }

            _lastSeen = _lastSeen > at ? _lastSeen : at;
            if (!isPage)
            {
                return false;
            }

            var first = !_pageSeen;
            _pageSeen = true;
            return first || (at - _wokenAt).Duration() <= WakeWindow;
        }
    }

    /// <summary>
    /// The proxy's clock where it is ahead: right after a resume the machine's own clock can
    /// still stand at the moment it was suspended, which would hide the sleep.
    /// </summary>
    private DateTimeOffset ArrivalOf(HttpRequest request)
    {
        var now = time.GetUtcNow();
        return request.Headers[ArrivalHeader].ToString() is ['t', '=', .. var micros]
            && long.TryParse(micros, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value / 1000 is var ms
            && ms > now.ToUnixTimeMilliseconds()
            && ms < (now + MaxClockLag).ToUnixTimeMilliseconds()
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
                : now;
    }
}
