namespace DAOlicious.Web.Import;

/// <summary>One ingest process at a time, and work that gives way to somebody waiting.</summary>
public sealed partial class ImportJobScheduler
{
    /// <summary>
    /// Waits until nobody else holds the turn, and holds it until the result is disposed. Two
    /// ingest processes next to the web app nearly fill the small machine (ADR 0003), so what
    /// starts one outside this queue takes a turn as well. The market search does not: a person
    /// waits for it on the page, and <see cref="MemoryGuard"/> stops it when memory runs low.
    /// </summary>
    public async Task<IDisposable> TakeTurnAsync(CancellationToken ct)
    {
        _ = await _turn.Reader.ReadAsync(ct).ConfigureAwait(false);
        return new Turn(() => _turn.Writer.TryWrite(true));
    }

    /// <summary>
    /// Runs <paramref name="work"/>, which nobody waits for, and stops it as soon as a job is queued
    /// that somebody does wait for. Only for work that can be stopped anywhere and goes on later.
    /// </summary>
    public async Task<ImportOutcome> RunGivingWayAsync(Func<CancellationToken, Task<ImportOutcome>> work, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        lock (_gate)
        {
            _givesWay = stop;
            if (_pending.Exists(id => SomebodyWaitsFor(_jobs[id])))
            {
                _ = stop.CancelAsync();
            }
        }

        try
        {
            return await work(stop.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _givesWay = null;
            }
        }
    }

    /// <summary>
    /// Not the re-rating after a start, not the search and not the translations that follow a recipe.
    /// What homemade links change counts: until it is done a recipe may lack an allergen.
    /// </summary>
    private static bool SomebodyWaitsFor(ImportJob job) =>
        job.Kind is not (ImportJobKind.Reevaluate or ImportJobKind.Discover or ImportJobKind.Translate);

    private sealed class Turn(Action giveBack) : IDisposable
    {
        private Action? _giveBack = giveBack;

        public void Dispose() => Interlocked.Exchange(ref _giveBack, null)?.Invoke();
    }
}
