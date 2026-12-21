namespace DAOlicious.Web.Household;

/// <summary>
/// The change signal of one household's data (ADR 0089 point 4): every write to one of its store
/// files that changes the content raises it (<see cref="Profiles.JsonListFile{T}"/> does so for
/// all stores), and open pages wait on it (<see cref="Pwa.LiveEndpoints"/>). Import drafts and
/// the loaded markets are files the ingest writes itself; their pages follow the running job.
/// </summary>
public sealed class HouseholdStamp
{
    /// <summary>
    /// A fresh prefix per process, so it also stands for the app version: after a deploy or a
    /// restart every open page refreshes once instead of missing a change made meanwhile.
    /// </summary>
    private static readonly string Boot = Guid.NewGuid().ToString("N")[..8];

    /// <summary>Changes made by the code running now and what it calls, while <see cref="CountOwn"/> counts.</summary>
    private static readonly AsyncLocal<OwnChanges?> Own = new();

    private long _changes;
    private TaskCompletionSource _changed = NewSignal();

    /// <summary>Changes with every bump; only compared for equality.</summary>
    public string Version => $"{Boot}.{Interlocked.Read(ref _changes)}";

    /// <summary>Records a change and wakes everyone who waits for one.</summary>
    public void Bump()
    {
        _ = Interlocked.Increment(ref _changes);
        if (Own.Value is { } own && own.Of == this)
        {
            _ = Interlocked.Increment(ref own.Count);
        }

        _ = Interlocked.Exchange(ref _changed, NewSignal()).TrySetResult();
    }

    /// <summary>
    /// Counts the changes the current request makes itself, so its answer can tell them from
    /// another person's write in the same moment: the result says whether all of them were its own.
    /// </summary>
    public Func<bool> CountOwn()
    {
        var from = Interlocked.Read(ref _changes);
        var own = Own.Value = new OwnChanges(this);
        return () => Interlocked.Read(ref _changes) - from == Interlocked.Read(ref own.Count);
    }

    /// <summary>Completes with the next change, or when <paramref name="cancel"/> fires (then it throws).</summary>
    public Task WaitForChangeAsync(CancellationToken cancel) => Volatile.Read(ref _changed).Task.WaitAsync(cancel);

    /// <summary>Continuations run off the writer's thread, so a waiting stream never runs inside a store's lock.</summary>
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed class OwnChanges(HouseholdStamp of)
    {
        public readonly HouseholdStamp Of = of;
        public long Count;
    }
}
