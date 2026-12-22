namespace DAOlicious.App.Core;

/// <summary>
/// Keeps the household on the device in step with the sign-in and the server, for all pages of the
/// app: loads it when somebody signs in, sends a change right after the tap, and says when
/// something changed. One instance per app.
/// </summary>
public sealed class HouseholdSync : IDisposable
{
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private string? _loadedFor;

    /// <summary>Follows <paramref name="session"/> and fills <paramref name="data"/>.</summary>
    public HouseholdSync(AppSession session, DeviceData data)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        (_session, _data) = (session, data);
        _session.Changed += FollowSession;
    }

    /// <summary>Raised after the data, the sign-in or <see cref="Problem"/> changed, on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// The household of whoever is signed in; null while nobody is, and until the first answer
    /// after somebody else signed in, so nobody sees or changes another account's data.
    /// </summary>
    public DeviceData? Data =>
        _session is { State: AppSessionState.SignedIn, Account: { } account } && _data.AccountId == account.Id ? _data : null;

    /// <summary>Why the last contact with the server failed, or null when it worked.</summary>
    public AppApiFailure? Problem { get; private set; }

    /// <summary>
    /// Makes a change on the device and sends it. The change counts at once; without a connection
    /// it waits and goes with the next <see cref="RefreshAsync"/> or change.
    /// </summary>
    /// <returns>The sending, which never fails; a page need not wait for it.</returns>
    public Task ChangeAsync(Action<DeviceData> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Data is not { } data)
        {
            return Task.CompletedTask;
        }

        change(data);
        Changed?.Invoke(this, EventArgs.Empty);
        return RunAsync(data.SendAsync);
    }

    /// <summary>Sends what waits and loads the household again, e.g. when the app comes back or the page is pulled down.</summary>
    public Task RefreshAsync() =>
        _session.State == AppSessionState.SignedIn ? RunAsync(_data.SyncAsync) : Task.CompletedTask;

    /// <summary>
    /// Signs out and deletes the household from the device. Sends what waits first; when something
    /// still waits, it only goes on with <paramref name="loseChanges"/>, because signing out deletes it.
    /// </summary>
    public async Task<SignOutOutcome> SignOutAsync(bool loseChanges = false)
    {
        if (Data is { HasWaiting: true } data && !loseChanges)
        {
            await RunAsync(data.SendAsync).ConfigureAwait(false);
            if (data.HasWaiting)
            {
                return Problem == AppApiFailure.Offline ? SignOutOutcome.Unreachable : SignOutOutcome.ChangesWait;
            }
        }

        if (!await _session.SignOutAsync().ConfigureAwait(false))
        {
            return SignOutOutcome.Unreachable;
        }

        await _data.ForgetAsync().ConfigureAwait(false);
        return SignOutOutcome.Done;
    }

    /// <inheritdoc/>
    public void Dispose() => _session.Changed -= FollowSession;

    private async Task RunAsync(Func<CancellationToken, Task<AppApiFailure?>> contact)
    {
        Problem = await contact(CancellationToken.None).ConfigureAwait(false);
        if (Problem == AppApiFailure.SignedOut && _session.State == AppSessionState.SignedIn)
        {
            // The session decides whether the token is really void, and then ends it.
            await _session.RestoreAsync().ConfigureAwait(false);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads the household once per sign-in; the session also reports a changed name.</summary>
    private void FollowSession(object? sender, EventArgs e)
    {
        var account = _session.Account?.Id;
        var load = account is not null && account != _loadedFor;
        _loadedFor = account;
        if (account is null)
        {
            Problem = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        if (load)
        {
            _ = RefreshAsync();
        }
    }
}

/// <summary>How signing out ended.</summary>
public enum SignOutOutcome
{
    /// <summary>Signed out; the household is gone from the device.</summary>
    Done = 0,

    /// <summary>The server could not be told; still signed in.</summary>
    Unreachable = 1,

    /// <summary>The server did not take changes made on the device, and signing out would lose them; still signed in.</summary>
    ChangesWait = 2,
}
