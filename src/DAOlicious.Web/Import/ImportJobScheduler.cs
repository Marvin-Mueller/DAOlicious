using System.Threading.Channels;

namespace DAOlicious.Web.Import;

/// <summary>The device a background import reports back to: its reminder subscription and the app's origin.</summary>
public sealed record PushTarget(string SubscriptionId, string Origin);

/// <summary>
/// Thread-safe, in-memory implementation of <see cref="IImportJobScheduler"/>.
/// Registered as a singleton; <see cref="ImportJobWorker"/> consumes it.
/// </summary>
public sealed class ImportJobScheduler : IImportJobScheduler
{
    /// <summary>How long finished jobs stay visible on their status page.</summary>
    public static readonly TimeSpan FinishedJobRetention = TimeSpan.FromHours(2);

    private const int MaxForeseen = 10;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, ImportJob> _jobs = [];
    private readonly Dictionary<Guid, TaskCompletionSource<ImportJob>> _completions = [];
    private readonly List<Guid> _pending = [];
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true });
    /// <summary>Holds the one turn while no ingest process runs (<see cref="TakeTurnAsync"/>).</summary>
    private readonly Channel<bool> _turn = Channel.CreateBounded<bool>(1);
    /// <summary>Stops the running job that gives way (<see cref="RunGivingWayAsync"/>); null = none does.</summary>
    private CancellationTokenSource? _givesWay;
    /// <summary>What looks at links showed lately, oldest first; each holds a small picture.</summary>
    private readonly List<(string Url, ImportSketch Sketch)> _foreseen = [];
    private readonly TimeProvider _time;
    private readonly Func<string?> _household;
    private readonly Func<PushTarget?> _device;

    /// <summary>Creates the queue. <paramref name="time"/> is injectable for tests.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="household">
    /// The household a new job imports for: the request's (ADR 0036); null or
    /// missing = household one.
    /// </param>
    /// <param name="device">
    /// The requesting device's push subscription and the app's origin, for the "done" push of a
    /// background import (<see cref="RunInBackground"/>); null = none.
    /// </param>
    public ImportJobScheduler(TimeProvider time, Func<string?>? household = null, Func<PushTarget?>? device = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _household = household ?? (() => null);
        _device = device ?? (() => null);
        _ = _turn.Writer.TryWrite(true);
    }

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

    /// <summary>Not the app's own upkeep: the re-rating after a start, what homemade links change, the search.</summary>
    private static bool SomebodyWaitsFor(ImportJob job) =>
        job.Kind is not (ImportJobKind.Reevaluate or ImportJobKind.Discover)
        && job is not { Kind: ImportJobKind.Homemade, Ingredient: null };

    /// <inheritdoc />
    public Guid RunInBackground(ImportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var target = _device();
        // The same import started again from another device keeps the first device's push.
        _ = Update(job.Id, j => j.InBackground ? j : j with { InBackground = true, PushTo = target?.SubscriptionId, PushOrigin = target?.Origin });
        return job.Id;
    }

    /// <inheritdoc />
    public void Foresee(string url, ImportSketch sketch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentNullException.ThrowIfNull(sketch);
        lock (_gate)
        {
            _ = _foreseen.RemoveAll(f => f.Url == url.Trim());
            _foreseen.Add((url.Trim(), sketch));
            if (_foreseen.Count > MaxForeseen)
            {
                _foreseen.RemoveAt(0);
            }
        }
    }

    /// <inheritdoc />
    public void Sketch(Guid id, ImportSketch sketch) => _ = Update(id, j => j with { Sketch = j.Sketch?.With(sketch) ?? sketch });

    /// <inheritdoc />
    public void MarkSeen(Guid id) => _ = Update(id, j => j.IsFinished ? j with { Seen = true } : j);

    /// <inheritdoc />
    public ImportJob EnqueueRecipe(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return Enqueue(ImportJobKind.Recipe, url.Trim());
    }

    /// <inheritdoc />
    public ImportJob EnqueueReevaluate() => Enqueue(ImportJobKind.Reevaluate, url: null);

    /// <inheritdoc />
    public ImportJob EnqueueDiscover(DateOnly day) =>
        EnqueueFor(householdId: null, ImportJobKind.Discover, url: null, day: day);

    /// <inheritdoc />
    public ImportJob EnqueueExtractDraft(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractDraft, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueExtractReceipt(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractReceipt, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueMatchPlate(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.MatchPlate, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueDesignMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.DesignMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueRecognise(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.Recognise, url: null, draftId);
    }

    /// <summary>
    /// Queues the reader of a recognised photo for <paramref name="householdId"/>. The worker's call: a job
    /// runs outside any request, so it names the household.
    /// </summary>
    public ImportJob EnqueueReader(ImportJobKind kind, string draftId, string? householdId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return EnqueueFor(householdId, kind, url: null, draftId);
    }

    /// <summary>
    /// The running job read a draft nobody has to check: the same job goes on and stores it, so
    /// whoever waits for it, on its page or by its ring, waits for the recipe.
    /// </summary>
    public void GoOnSaving(Guid id, ImportSketch sketch)
    {
        ArgumentNullException.ThrowIfNull(sketch);
        _ = Update(id, j => j with { Kind = ImportJobKind.SaveDraft, Unchecked = true, Sketch = j.Sketch?.With(sketch) ?? sketch });
    }

    /// <inheritdoc />
    public ImportJob EnqueueSaveDraft(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.SaveDraft, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueProduct(string barcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        return Enqueue(ImportJobKind.Product, url: null, barcode: barcode);
    }

    /// <inheritdoc />
    public ImportJob EnqueueExtractLabel(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ExtractLabel, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueSaveLabel(string draftId, string barcode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        ArgumentException.ThrowIfNullOrWhiteSpace(barcode);
        return Enqueue(ImportJobKind.SaveLabel, url: null, draftId, barcode);
    }

    /// <inheritdoc />
    public ImportJob EnqueueReadMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.ReadMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueRateMenu(string draftId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draftId);
        return Enqueue(ImportJobKind.RateMenu, url: null, draftId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueVariant(string recipeId, string swaps, string? onBase = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(swaps);
        var variantBase = onBase is null or DAOlicious.Data.StoredVariant.OriginalBase ? null : onBase;
        return Enqueue(ImportJobKind.Variant, url: null, variantOf: recipeId, swaps: swaps, variantBase: variantBase);
    }

    /// <inheritdoc />
    public ImportJob EnqueueHomemade(string ingredient, string? recipeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ingredient);
        return Enqueue(ImportJobKind.Homemade, url: null, ingredient: ingredient, homemadeRecipe: recipeId);
    }

    /// <inheritdoc />
    public ImportJob EnqueueHomemadeRefresh() => EnqueueHomemadeRefresh(_household());

    /// <summary>
    /// Queues rating what <paramref name="householdId"/>'s homemade links change after it saved or
    /// imported a recipe. The worker's call: a job runs outside any request, so it names the household.
    /// </summary>
    public ImportJob EnqueueHomemadeRefresh(string? householdId) =>
        EnqueueFor(householdId, ImportJobKind.Homemade, url: null);

    /// <inheritdoc />
    public ImportJob? Find(Guid id)
    {
        lock (_gate)
        {
            return _jobs.GetValueOrDefault(id);
        }
    }

    /// <inheritdoc />
    public int JobsAhead(Guid id)
    {
        lock (_gate)
        {
            var index = _pending.IndexOf(id);
            if (index < 0)
            {
                return 0;
            }

            var running = _jobs.Values.Count(j => j.State == ImportJobState.Running);
            return index + running;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ImportJob> Recent(int count)
    {
        lock (_gate)
        {
            return [.. _jobs.Values.OrderByDescending(j => j.EnqueuedAt).Take(count)];
        }
    }

    /// <inheritdoc />
    public async Task<ImportJob> WaitForCompletionAsync(Guid id, CancellationToken ct)
    {
        Task<ImportJob> completion;
        lock (_gate)
        {
            if (!_completions.TryGetValue(id, out var tcs))
            {
                return _jobs.TryGetValue(id, out var job)
                    ? job
                    : throw new KeyNotFoundException($"Import job {id} is unknown.");
            }

            completion = tcs.Task;
        }

        return await completion.WaitAsync(ct).ConfigureAwait(false);
    }

    // ------------------------------------------------------------------
    // Worker side
    // ------------------------------------------------------------------

    /// <summary>Waits for the next queued job ID. Used by <see cref="ImportJobWorker"/> only.</summary>
    public ValueTask<Guid> DequeueAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);

    /// <summary>Marks a job as running and returns its snapshot (null if unknown).</summary>
    public ImportJob? MarkRunning(Guid id) =>
        Update(id, job =>
        {
            _ = _pending.Remove(id);
            return job with { State = ImportJobState.Running, StartedAt = _time.GetUtcNow() };
        });

    /// <summary>Stores the latest progress reported by the pipeline.</summary>
    public void ReportProgress(Guid id, ImportProgress progress) =>
        _ = Update(id, job => progress?.Sketch is { } sketch
            ? job with { Sketch = job.Sketch?.With(sketch) ?? sketch }
            : job with { Progress = progress });

    /// <summary>Stores the outcome, finishes the job and wakes up waiters.</summary>
    public void Complete(Guid id, ImportOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        TaskCompletionSource<ImportJob>? tcs;
        ImportJob? finished;
        lock (_gate)
        {
            finished = UpdateLocked(id, job => job with
            {
                State = outcome.IsSuccess ? ImportJobState.Succeeded : ImportJobState.Failed,
                FinishedAt = _time.GetUtcNow(),
                Outcome = outcome,
            });
            _ = _completions.Remove(id, out tcs);
            _ = _pending.Remove(id);
        }

        if (finished is not null)
        {
            _ = tcs?.TrySetResult(finished);
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private ImportJob Enqueue(ImportJobKind kind, string? url, string? draftId = null, string? barcode = null, string? variantOf = null, string? swaps = null, string? variantBase = null, string? ingredient = null, string? homemadeRecipe = null) =>
        EnqueueFor(_household(), kind, url, draftId, barcode, variantOf, swaps, variantBase, ingredient, homemadeRecipe);

    private ImportJob EnqueueFor(string? householdId, ImportJobKind kind, string? url, string? draftId = null, string? barcode = null, string? variantOf = null, string? swaps = null, string? variantBase = null, string? ingredient = null, string? homemadeRecipe = null, DateOnly? day = null)
    {
        ImportJob job;
        var household = householdId is Household.HouseholdRegistry.HomeId ? null : householdId;
        var isRefresh = kind == ImportJobKind.Homemade && ingredient is null;
        lock (_gate)
        {
            PruneLocked();

            var existing = _jobs.Values.FirstOrDefault(j =>
                !j.IsFinished && !(isRefresh && j.State == ImportJobState.Running) && j.Kind == kind && string.Equals(j.Url, url, StringComparison.Ordinal)
                && string.Equals(j.DraftId, draftId, StringComparison.Ordinal)
                && string.Equals(j.Barcode, barcode, StringComparison.Ordinal)
                && string.Equals(j.HouseholdId, household, StringComparison.Ordinal)
                && string.Equals(j.VariantOf, variantOf, StringComparison.Ordinal)
                && string.Equals(j.Swaps, swaps, StringComparison.Ordinal)
                && string.Equals(j.VariantBase, variantBase, StringComparison.Ordinal)
                && string.Equals(j.Ingredient, ingredient, StringComparison.Ordinal)
                && string.Equals(j.HomemadeRecipe, homemadeRecipe, StringComparison.Ordinal));
            if (existing is not null)
            {
                return existing;
            }

            job = new ImportJob(Guid.NewGuid(), kind, url, ImportJobState.Queued, _time.GetUtcNow(), DraftId: draftId, Barcode: barcode, HouseholdId: household, VariantOf: variantOf, Swaps: swaps, VariantBase: variantBase, Ingredient: ingredient, HomemadeRecipe: homemadeRecipe, Day: day, Sketch: kind == ImportJobKind.Recipe ? _foreseen.Find(f => f.Url == url).Sketch : null);
            _jobs[job.Id] = job;
            _completions[job.Id] = new TaskCompletionSource<ImportJob>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(job.Id);
            if (SomebodyWaitsFor(job))
            {
                _ = _givesWay?.CancelAsync();
            }
        }

        // Unbounded channel: TryWrite only fails after Complete(), which we never call.
        _ = _channel.Writer.TryWrite(job.Id);
        return job;
    }

    private ImportJob? Update(Guid id, Func<ImportJob, ImportJob> change)
    {
        lock (_gate)
        {
            return UpdateLocked(id, change);
        }
    }

    private ImportJob? UpdateLocked(Guid id, Func<ImportJob, ImportJob> change)
    {
        if (!_jobs.TryGetValue(id, out var job))
        {
            return null;
        }

        var updated = change(job);
        _jobs[id] = updated;
        return updated;
    }

    private void PruneLocked()
    {
        var cutoff = _time.GetUtcNow() - FinishedJobRetention;
        var expired = _jobs.Values
            .Where(j => j.IsFinished && j.FinishedAt < cutoff)
            .Select(j => j.Id)
            .ToList();
        foreach (var id in expired)
        {
            _ = _jobs.Remove(id);
        }
    }

    private sealed class Turn(Action giveBack) : IDisposable
    {
        private Action? _giveBack = giveBack;

        public void Dispose() => Interlocked.Exchange(ref _giveBack, null)?.Invoke();
    }
}
