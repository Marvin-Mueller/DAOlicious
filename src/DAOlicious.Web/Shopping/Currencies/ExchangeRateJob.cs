namespace DAOlicious.Web.Shopping.Currencies;

/// <summary>
/// Brings the day's exchange rate from the European Central Bank in the background (ADR 0102), so no page ever
/// waits for it. The bank publishes once per working day; the request says nothing about any household.
/// Without an answer the last rate stays, with its day.
/// </summary>
public sealed partial class ExchangeRateJob(
    IHttpClientFactory clients, ExchangeRates rates, IConfiguration configuration, IHostEnvironment environment,
    TimeProvider time, ILogger<ExchangeRateJob> logger) : BackgroundService
{
    /// <summary>Name of the configured HTTP client.</summary>
    public const string ClientName = "exchange-rates";

    /// <summary>Setting that turns it on or off; without it, it runs in production only.</summary>
    public const string Setting = "Daolicious:ExchangeRates";

    /// <summary>Time between two rates: the machine sleeps a lot, so not a fixed hour.</summary>
    internal static readonly TimeSpan Every = TimeSpan.FromHours(12);

    /// <summary>Time until the next try after a failure.</summary>
    internal static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    private static readonly Uri Source = new("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml");

    private DateTimeOffset _next = DateTimeOffset.MinValue;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!(configuration.GetValue<bool?>(Setting) ?? environment.IsProduction()))
        {
            return;
        }

        // The first tick comes after a minute: a start has better things to do.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                _ = await TryReadAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The app stops.
        }
    }

    /// <summary>Reads the rate when it is due; true when a rate was stored.</summary>
    internal async Task<bool> TryReadAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        // The bank publishes once a day: with today's rate there is nothing newer, also after a restart.
        if (now < _next || rates.Franc.On >= DateOnly.FromDateTime(now.UtcDateTime))
        {
            return false;
        }

        _next = now + RetryAfter;
        try
        {
            var xml = await clients.CreateClient(ClientName).GetStringAsync(Source, ct).ConfigureAwait(false);
            if (ExchangeRates.Parse(xml, DateOnly.FromDateTime(now.UtcDateTime)) is not { } rate)
            {
                LogUnreadable(logger);
                return false;
            }

            rates.Keep(rate);
            _next = now + Every;
            return true;
        }
        // Whatever is wrong with the answer: an exception leaving this service would stop the whole app.
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LogFailed(logger, e);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Exchange rate: the answer holds no usable rate")]
    private static partial void LogUnreadable(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Exchange rate: not reachable, the last one stays")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
