using System.Text.Json;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>Whether the app is signed in.</summary>
public enum AppSessionState
{
    /// <summary>The kept sign-in has not been read yet.</summary>
    Starting = 0,

    /// <summary>Nobody is signed in.</summary>
    SignedOut = 1,

    /// <summary>Signed in with a device token; also without a connection.</summary>
    SignedIn = 2,
}

/// <summary>How a sign-in ended.</summary>
public enum SignInOutcome
{
    /// <summary>Signed in.</summary>
    Done = 0,

    /// <summary>The person closed the passkey dialog.</summary>
    Cancelled = 1,

    /// <summary>No passkey on this device, or the server or the system refused it.</summary>
    Refused = 2,

    /// <summary>No connection, or the server failed.</summary>
    Unreachable = 3,

    /// <summary>The server speaks a newer contract: the app needs an update.</summary>
    AppTooOld = 4,

    /// <summary>Too many failed attempts: the server accepts none for some minutes.</summary>
    TooManyAttempts = 5,
}

/// <summary>
/// The app's sign-in (ADR 0037, point 5): passkey dialog, device token and the account it belongs
/// to. The token lives in the device's safe and on <paramref name="client"/>; only a server that
/// refuses it ends the session, so the app stays signed in without a connection.
/// </summary>
/// <param name="client">The app API client the token is set on.</param>
/// <param name="dialog">The system's passkey dialog.</param>
/// <param name="secrets">The device's safe.</param>
/// <param name="deviceName">Name shown in the list of signed-in apps (e.g. "iPhone").</param>
public sealed class AppSession(AppApiClient client, IPasskeyDialog dialog, ISecretStore secrets, string deviceName) : IDisposable
{
    private sealed record Kept(string Token, AppAccountInfo Account);

    /// <summary>Start-up, sign-in and sign-out change the same token; one after the other.</summary>
    private readonly SemaphoreSlim _turn = new(1, 1);

    /// <summary>Raised after <see cref="State"/> or <see cref="Account"/> changed, on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether the app is signed in.</summary>
    public AppSessionState State { get; private set; }

    /// <summary>Who is signed in, or null.</summary>
    public AppAccountInfo? Account { get; private set; }

    /// <summary>
    /// Nobody is signed in only because the device's safe could not be read: the sign-in may still
    /// be in there, so what belongs to it must not be deleted.
    /// </summary>
    public bool KeptUnread { get; private set; }

    /// <summary>
    /// Reads the kept sign-in at the start of the app, then asks the server whether the token still
    /// counts. Signed in from the first step on, so an offline start shows the cached household.
    /// </summary>
    public async Task RestoreAsync(CancellationToken cancel = default)
    {
        await _turn.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if (Read(await secrets.ReadAsync().ConfigureAwait(false)) is not { } kept)
            {
                Set(token: null, account: null);
                return;
            }

            Set(kept.Token, kept.Account);
            var me = await client.MeAsync(cancel).ConfigureAwait(false);
            if (me.Account != kept.Account)
            {
                await KeepAsync(kept.Token, me.Account).ConfigureAwait(false);
            }
        }
        catch (SecretUnreadableException) when (State == AppSessionState.SignedIn)
        {
            // Only asked again because the server refused the token in use: there is nothing to keep.
            Forget();
        }
        catch (SecretUnreadableException)
        {
            Set(token: null, account: null, keptUnread: true);
        }
        catch (AppApiException e) when (e.Failure == AppApiFailure.SignedOut)
        {
            Forget();
        }
        catch (AppApiException)
        {
            // Offline or a failing server says nothing about the token.
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <summary>Signs in with a passkey: options from the server, the system's dialog, a token for this device.</summary>
    public async Task<SignInOutcome> SignInAsync(CancellationToken cancel = default)
    {
        await _turn.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            var options = await client.SignInOptionsAsync(cancel).ConfigureAwait(false);
            var credential = await dialog.AssertAsync(options, cancel).ConfigureAwait(false);
            var answer = await client.SignInAsync(new AppSignInRequest(credential, deviceName), cancel).ConfigureAwait(false);
            await KeepAsync(answer.Token, answer.Account).ConfigureAwait(false);
            return SignInOutcome.Done;
        }
        catch (PasskeyException e)
        {
            return e.Failure == PasskeyFailure.Cancelled ? SignInOutcome.Cancelled : SignInOutcome.Refused;
        }
        catch (AppApiException e)
        {
#pragma warning disable IDE0072 // Everything else is a sign-in the server did not accept.
            return e.Failure switch
            {
                AppApiFailure.Offline or AppApiFailure.ServerError => SignInOutcome.Unreachable,
                AppApiFailure.TooManyAttempts => SignInOutcome.TooManyAttempts,
                AppApiFailure.WrongVersion => SignInOutcome.AppTooOld,
                _ => SignInOutcome.Refused,
            };
#pragma warning restore IDE0072
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <summary>
    /// Signs this device out. When the server could not be told, the token would stay valid
    /// there, so the app stays signed in and the person can try again.
    /// </summary>
    /// <returns>Why the server could not be told, or null when signed out.</returns>
    public async Task<AppApiFailure?> SignOutAsync(CancellationToken cancel = default)
    {
        await _turn.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            await client.SignOutAsync(cancel).ConfigureAwait(false);
            Forget();
            return null;
        }
        catch (AppApiException e) when (e.Failure == AppApiFailure.SignedOut)
        {
            Forget();
            return null;
        }
        catch (AppApiException e)
        {
            return e.Failure;
        }
        finally
        {
            _ = _turn.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _turn.Dispose();

    private async Task KeepAsync(string token, AppAccountInfo account)
    {
        await secrets.WriteAsync(JsonSerializer.Serialize(new Kept(token, account), AppApiContract.JsonOptions)).ConfigureAwait(false);
        Set(token, account);
    }

    private void Forget()
    {
        secrets.Clear();
        Set(token: null, account: null);
    }

    private void Set(string? token, AppAccountInfo? account, bool keptUnread = false)
    {
        KeptUnread = keptUnread;
        client.Token = token;
        Account = account;
        State = token is null ? AppSessionState.SignedOut : AppSessionState.SignedIn;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static Kept? Read(string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Kept>(secret, AppApiContract.JsonOptions) is { Token.Length: > 0, Account: not null } kept ? kept : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
