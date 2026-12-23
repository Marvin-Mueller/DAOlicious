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
    private TimeSpan _clockLag;
    private bool _pageOpened;

    /// <summary>
    /// Notes a request. True when it has to wait for the machine: it woke it or came right
    /// behind, or nobody has opened a page since the start (<see cref="PageOpened"/>).
    /// </summary>
    /// <param name="request">Any request, the health probe included.</param>
    public bool Arrives(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_gate)
        {
            var at = ArrivalOf(request);
            if (_lastSeen is not { } last || at - last > Silence)
            {
                _wokenAt = at;
            }

            // Also when that is earlier: one wrong time from outside must not hide later sleeps.
            _lastSeen = at;
            return !_pageOpened || (at - _wokenAt).Duration() <= WakeWindow;
        }
    }

    /// <summary>
    /// A person got a page (<see cref="UsageCounting.IsOpenedPage"/>), so its compiling is paid
    /// for. The deploy's smoke test, live streams and copies stored ahead do not count: they
    /// would use up the mark before anyone opens a page.
    /// </summary>
    public void PageOpened()
    {
        lock (_gate)
        {
            _pageOpened = true;
        }
    }

    /// <summary>
    /// The proxy's clock where it is ahead: right after a resume the machine's own clock can
    /// still stand at the moment it was suspended, which would hide the sleep. Requests that
    /// bypass the proxy (the health probe) are moved by the lag it showed last.
    /// </summary>
    private DateTimeOffset ArrivalOf(HttpRequest request)
    {
        var now = time.GetUtcNow();
        if (request.Headers[ArrivalHeader].ToString() is ['t', '=', .. var micros]
            && long.TryParse(micros, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value / 1000 is var ms
            && ms < (now + MaxClockLag).ToUnixTimeMilliseconds())
        {
            var lag = DateTimeOffset.FromUnixTimeMilliseconds(ms) - now;
            _clockLag = lag > TimeSpan.Zero ? lag : TimeSpan.Zero;
        }

        return now + _clockLag;
    }
}
