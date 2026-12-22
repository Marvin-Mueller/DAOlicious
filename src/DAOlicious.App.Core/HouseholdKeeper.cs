using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>
/// Keeps <see cref="DeviceData"/> in step with the sign-in: loads the household when someone signs
/// in, deletes it when nobody is, and tells every open page when to read again. One per app.
/// </summary>
public sealed class HouseholdKeeper : IDisposable
{
    private readonly DeviceData _data;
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
        (_data, _session) = (data, session);
        _session.Changed += Follow;
    }

    /// <summary>
    /// The household of whoever is signed in; null while nobody is, and until the first answer after
    /// somebody else signed in, so nobody sees another account's data.
    /// </summary>
    public DeviceData? Data =>
        _session is { State: AppSessionState.SignedIn, Account: { } account } && _data.AccountId == account.Id ? _data : null;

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
            Failure = await _data.SyncAsync(cancel).ConfigureAwait(false);
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidOperationException or NotSupportedException)
        {
            // A full disk or an answer this build cannot read: most callers do not wait for this
            // task, so the page has to say it.
            Failure = AppApiFailure.ServerError;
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
        if (Data is not { } data || data.Today() is not { } before)
        {
            return false;
        }

        data.Choose(field, value);
        var after = data.Today() ?? before;
        var changed = before.Party.Key != after.Party.Key
            && !data.RecipesFor(before.Party).Select(r => r.Verdict).SequenceEqual(data.RecipesFor(after.Party).Select(r => r.Verdict));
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
        await _data.ForgetAsync().ConfigureAwait(false);
        Failure = null;
        Notify();
    }

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}
