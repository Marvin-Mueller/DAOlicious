using Microsoft.Data.Sqlite;

namespace DAOlicious.App.Core;

/// <summary>
/// Keeps the household on the device in step with the sign-in and the server, for all pages of the
/// app: loads it when somebody signs in, sends a change right after the tap, deletes it when nobody
/// is signed in, and says when something changed. One instance per app.
/// </summary>
public sealed class HouseholdSync : IDisposable
{
    private readonly AppSession _session;
    private readonly DeviceData _data;
    private string? _loadedFor;
    private int _running;

    /// <summary>Follows <paramref name="session"/> and fills <paramref name="data"/>.</summary>
    public HouseholdSync(AppSession session, DeviceData data)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        (_session, _data) = (session, data);
        _session.Changed += FollowSession;
        _data.Photos.Changed += FollowPhotos;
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

    /// <summary>A contact with the server is running.</summary>
    public bool Syncing => Volatile.Read(ref _running) > 0;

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
        return RunAsync(data.SendAsync);
    }

    /// <summary>
    /// Sends what waits and loads the household again. <see cref="Changed"/> comes as soon as a part
    /// is stored, so the shopping list does not wait for the recipes.
    /// </summary>
    /// <param name="recipesOnlyWhenOld">True when nobody asked for it, e.g. the app came back: recipes loaded within the hour stay.</param>
    public Task RefreshAsync(bool recipesOnlyWhenOld = false) =>
        _session.State == AppSessionState.SignedIn
            ? RunAsync(cancel => _data.SyncAsync(recipesOnlyWhenOld, Notify, cancel))
            : Task.CompletedTask;

    /// <summary>The person has seen which changes to one part the server did not take (<see cref="DeviceData.Refused"/>).</summary>
    /// <param name="lane">The part.</param>
    public void ClearRefused(OutboxLane lane)
    {
        Data?.ClearRefused(lane);
        Notify();
    }

    /// <summary>One tap in the "Today for" sheet, kept on the device; true when a recipe now has another verdict.</summary>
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

    /// <summary>
    /// Signs out and deletes the household from the device. Sends what waits first; when something
    /// still waits, it only goes on with <paramref name="loseChanges"/>, because signing out deletes it.
    /// </summary>
    public async Task<SignOutOutcome> SignOutAsync(bool loseChanges = false)
    {
        if (Data is { HasWaiting: true } data)
        {
            await RunAsync(data.SendAsync).ConfigureAwait(false);
            if (data.HasWaiting && !loseChanges)
            {
                return _session.State == AppSessionState.SignedOut ? SignOutOutcome.ChangesKept : WhyWaiting();
            }
        }

        if (await _session.SignOutAsync().ConfigureAwait(false) is { } failure)
        {
#pragma warning disable IDE0072 // Every other failure is an answer from a server that did not sign out.
            return failure switch
            {
                AppApiFailure.Offline => SignOutOutcome.Unreachable,
                AppApiFailure.WrongVersion => SignOutOutcome.AppTooOld,
                _ => SignOutOutcome.ServerFailed,
            };
#pragma warning restore IDE0072
        }

        await _data.ForgetAsync().ConfigureAwait(false);
        return SignOutOutcome.Done;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _session.Changed -= FollowSession;
        _data.Photos.Changed -= FollowPhotos;
    }

    private void FollowPhotos(object? sender, EventArgs e) => Notify();

    private SignOutOutcome WhyWaiting() => Problem == AppApiFailure.Offline ? SignOutOutcome.Unreachable : SignOutOutcome.ChangesWait;

    /// <summary>One contact with the server; pages read again when it starts (a change is already stored) and when it ends.</summary>
    private async Task RunAsync(Func<CancellationToken, Task<AppApiFailure?>> contact)
    {
        _ = Interlocked.Increment(ref _running);
        Notify();
        try
        {
            Problem = await contact(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidOperationException or NotSupportedException)
        {
            // A full disk or an answer this build cannot read: most callers do not wait for this
            // task, so the page has to say it.
            Problem = AppApiFailure.ServerError;
        }
        finally
        {
            _ = Interlocked.Decrement(ref _running);
        }

        if (Problem is null)
        {
            _data.Photos.TryAgain();
        }

        if (Problem == AppApiFailure.SignedOut && _session.State == AppSessionState.SignedIn)
        {
            // The session decides whether the token is really void, and then ends it.
            await _session.RestoreAsync().ConfigureAwait(false);
        }

        Notify();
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

        if (load)
        {
            // Tells the pages itself, when they can see that the loading runs.
            _ = RefreshAsync();
            return;
        }

        Notify();
        if (_session is { State: AppSessionState.SignedOut, KeptUnread: false })
        {
            _ = ForgetAsync();
        }
    }

    /// <summary>
    /// A session that ended without <see cref="SignOutAsync"/> (a revoked token) leaves nothing on the
    /// device, except while unsent changes wait for the same account's next sign-in. Nor is anything
    /// deleted while the safe cannot be read: the sign-in may still be in there.
    /// </summary>
    private async Task ForgetAsync()
    {
        await _data.ForgetAsync(unlessWaiting: true).ConfigureAwait(false);
        Notify();
    }

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}

/// <summary>How signing out ended.</summary>
public enum SignOutOutcome
{
    /// <summary>Signed out; the household is gone from the device.</summary>
    Done = 0,

    /// <summary>No connection, so the server could not be told; still signed in.</summary>
    Unreachable = 1,

    /// <summary>The server did not take changes made on the device, and signing out would lose them; still signed in.</summary>
    ChangesWait = 2,

    /// <summary>
    /// The server had ended this sign-in before the changes arrived: signed out, and the changes stay
    /// on the device for the same account's next sign-in.
    /// </summary>
    ChangesKept = 3,

    /// <summary>The server speaks a newer contract, so it could not be told; still signed in.</summary>
    AppTooOld = 4,

    /// <summary>The server answered with a failure; still signed in, trying later helps.</summary>
    ServerFailed = 5,
}
