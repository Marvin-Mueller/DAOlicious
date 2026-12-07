namespace DAOlicious.Web.Shopping;

/// <summary>
/// Rate limit in front of the Overpass loader (public service with few slots per IP): one
/// load at a time, and at least <see cref="MinGap"/> between two requests (a different
/// search waits for the rest of the gap). Within <see cref="MinInterval"/> of the last load
/// the same search (rounded place, radius, origin) reuses that result instead of asking
/// Overpass again (double taps, two phones at once). A failed load is only reused for
/// <see cref="RetryInterval"/>, so "try again" soon works.
/// </summary>
/// <param name="inner">The real loader.</param>
/// <param name="clock">Time source.</param>
/// <param name="delay">Waits for the rest of the gap; tests pass one that moves their clock.</param>
public sealed class ThrottledMarketLoader(
    IMarketLoader inner, TimeProvider clock, Func<TimeSpan, CancellationToken, Task>? delay = null) : IMarketLoader, IDisposable
{
    /// <summary>Time within which the same search reuses the last result.</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    /// <summary>Minimum time before a new attempt after a failed load.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    /// <summary>Minimum time between any two requests to Overpass.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromSeconds(15);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? ((wait, ct) => Task.Delay(wait, clock, ct));
    private readonly SemaphoreSlim _flight = new(1, 1);
    private DateTimeOffset? _lastAt;
    private bool _lastResult;
    private MarketSearch? _lastSearch;

    /// <inheritdoc/>
    public async Task<bool> LoadAsync(MarketSearch search, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);
        var key = search.Normalized();
        await _flight.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_lastAt is { } last)
            {
                var since = clock.GetUtcNow() - last;
                if (key == _lastSearch && since < (_lastResult ? MinInterval : RetryInterval))
                {
                    return _lastResult;
                }

                if (since < MinGap)
                {
                    await _delay(MinGap - since, ct).ConfigureAwait(false);
                }
            }

            _lastResult = await inner.LoadAsync(search, ct).ConfigureAwait(false);
            _lastSearch = key;
            _lastAt = clock.GetUtcNow();
            return _lastResult;
        }
        finally
        {
            _ = _flight.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _flight.Dispose();
}
