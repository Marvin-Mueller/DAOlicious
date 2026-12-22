namespace DAOlicious.App.Core;

/// <summary>
/// Keeps <see cref="DeviceData"/> in step with the sign-in: loads the household when someone signs
/// in, deletes it when nobody is, and tells every open page when to read again. One per app.
/// </summary>
public sealed class HouseholdKeeper : IDisposable
{
    private readonly AppSession _session;
    private readonly Lock _gate = new();
    private string? _account;
    private int _running;

    /// <summary>Follows <paramref name="session"/> from now on.</summary>
    /// <param name="data">The household on this device.</param>
    /// <param name="session">The app's sign-in.</param>
    public HouseholdKeeper(DeviceData data, AppSession session)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(session);
        (Data, _session) = (data, session);
        _session.Changed += Follow;
    }

    /// <summary>The household on this device.</summary>
    public DeviceData Data { get; }

    /// <summary>A sync is running.</summary>
    public bool Syncing => Volatile.Read(ref _running) > 0;

    /// <summary>Why the last sync did not get everything; null when it did.</summary>
    public AppApiFailure? Failure { get; private set; }

    /// <summary>Raised when a page should read again, on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Sends what waits and loads what changed; does nothing while nobody is signed in.</summary>
    public async Task SyncAsync(CancellationToken cancel = default)
    {
        if (_session.State != AppSessionState.SignedIn)
        {
            return;
        }

        _ = Interlocked.Increment(ref _running);
        Notify();
        try
        {
            Failure = await Data.SyncAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            _ = Interlocked.Decrement(ref _running);
            Notify();
        }

        if (Failure == AppApiFailure.SignedOut)
        {
            // The server refused the token: the session asks for itself and then ends.
            await _session.RestoreAsync(cancel).ConfigureAwait(false);
        }
    }

    /// <summary>One tap in the "Today for" sheet; true when a recipe now has another verdict.</summary>
    /// <param name="field">Which field, as in <see cref="DeviceData.Choose"/>.</param>
    /// <param name="value">Its value.</param>
    public bool Choose(string field, string value)
    {
        if (Data.Today() is not { } before)
        {
            return false;
        }

        Data.Choose(field, value);
        var after = Data.Today() ?? before;
        var changed = before.Party.Key != after.Party.Key
            && !Data.RecipesFor(before.Party).Select(r => r.Verdict).SequenceEqual(Data.RecipesFor(after.Party).Select(r => r.Verdict));
        Notify();
        return changed;
    }

    /// <inheritdoc/>
    public void Dispose() => _session.Changed -= Follow;

    private void Follow(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            var account = _session.Account?.Id;
            if (account == _account && _session.State != AppSessionState.SignedOut)
            {
                return;
            }

            _account = account;
        }

        _ = _session.State == AppSessionState.SignedIn ? SyncAsync() : ForgetAsync();
    }

    private async Task ForgetAsync()
    {
        await Data.ForgetAsync().ConfigureAwait(false);
        Failure = null;
        Notify();
    }

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}
