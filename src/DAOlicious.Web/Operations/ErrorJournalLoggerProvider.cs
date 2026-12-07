namespace DAOlicious.Web.Operations;

/// <summary>Sends every log entry of level Error or higher to the <see cref="ErrorJournal"/>, except client errors (400).</summary>
public sealed class ErrorJournalLoggerProvider(ErrorJournal journal) : ILoggerProvider
{
    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new JournalLogger(journal, categoryName);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class JournalLogger(ErrorJournal journal, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Error and not LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            // Client mistakes (missing form, failed antiforgery) answer 400 and are no server fault.
            if (IsEnabled(logLevel) && exception is not BadHttpRequestException)
            {
                journal.Record(category, formatter(state, exception), exception);
            }
        }
    }
}
