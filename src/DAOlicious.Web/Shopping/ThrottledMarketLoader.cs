namespace DAOlicious.Web.Shopping;

/// <summary>
/// Rate limit in front of the Overpass loader (public service with few slots per IP): one
/// load at a time and at least <see cref="MinGap"/> between two requests. A request that
/// comes too soon (or while one runs) gets <see cref="MarketLoad.TooSoon"/> right away
/// instead of waiting inside the request, so the page can say "try again shortly". Within
/// <see cref="MinInterval"/> of the last load the same search (rounded place, radius,
/// origin) reuses that result (double taps, two phones at once). A failed load is only
/// reused for <see cref="RetryInterval"/>, so "try again" soon works.
/// </summary>
public sealed class ThrottledMarketLoader(IMarketLoader inner, TimeProvider clock) : IMarketLoader, IDisposable
{
    /// <summary>Time within which the same search reuses the last result.</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    /// <summary>Time within which the same search reuses a failure.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    /// <summary>Minimum time between any two requests to Overpass.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromSeconds(15);

    private readonly SemaphoreSlim _flight = new(1, 1);
    private DateTimeOffset? _lastAt;
    private MarketLoad _lastResult;
    private MarketSearch? _lastSearch;

    /// <inheritdoc/>
    public async Task<MarketLoad> LoadAsync(MarketSearch search, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(search);
        var key = search.Normalized();
        if (!await _flight.WaitAsync(TimeSpan.Zero, ct).ConfigureAwait(false))
        {
            return MarketLoad.TooSoon;
        }

        try
        {
            if (_lastAt is { } last)
            {
                var since = clock.GetUtcNow() - last;
                var reuseFor = _lastResult == MarketLoad.Loaded ? MinInterval : RetryInterval;
                if (key == _lastSearch && since < reuseFor)
                {
                    return _lastResult;
                }

                if (since < MinGap)
                {
                    return MarketLoad.TooSoon;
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
