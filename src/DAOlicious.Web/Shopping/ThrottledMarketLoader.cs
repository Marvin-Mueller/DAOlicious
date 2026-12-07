namespace DAOlicious.Web.Shopping;

/// <summary>
/// Rate limit in front of the Overpass loader (public service with few slots per IP): one
/// load at a time, and within <see cref="MinInterval"/> of the last load the result of that
/// load is reused instead of asking Overpass again (double taps, two phones at once). A
/// failed load is only reused for <see cref="RetryInterval"/>, so "try again" soon works.
/// </summary>
public sealed class ThrottledMarketLoader(IMarketLoader inner, TimeProvider clock) : IMarketLoader, IDisposable
{
    /// <summary>Minimum time between two requests to Overpass.</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);

    /// <summary>Minimum time before a new attempt after a failed load.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _flight = new(1, 1);
    private DateTimeOffset? _lastAt;
    private bool _lastResult;

    /// <inheritdoc/>
    public async Task<bool> LoadAsync(double lat, double lon, CancellationToken ct)
    {
        await _flight.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_lastAt is { } last && clock.GetUtcNow() - last < (_lastResult ? MinInterval : RetryInterval))
            {
                return _lastResult;
            }

            _lastResult = await inner.LoadAsync(lat, lon, ct).ConfigureAwait(false);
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
