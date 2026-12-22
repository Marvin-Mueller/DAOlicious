#if ANDROID
using Android.OS;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using DAOlicious.App.Core;

namespace DAOlicious.App.Accounts;

/// <summary>Android's passkey dialog (Credential Manager); it speaks WebAuthn JSON itself.</summary>
internal sealed class PasskeyDialog : IPasskeyDialog
{
    /// <inheritdoc/>
    public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var activity = Platform.CurrentActivity ?? throw new PasskeyException(PasskeyFailure.Failed, "no_activity");
            using var request = new GetCredentialRequest([new GetPublicKeyCredentialOption(optionsJson)]);
            using var signal = new CancellationSignal();
            using var answer = new Callback();
            await using var stop = cancel.Register(signal.Cancel);
            ICredentialManager.Create(activity)
                .GetCredentialAsync(activity, request, signal, ContextCompat.GetMainExecutor(activity)!, answer);
            return await answer.Json;
        });

    /// <summary>Hands over the dialog's answer.</summary>
    private sealed class Callback : Java.Lang.Object, ICredentialManagerCallback
    {
        private readonly TaskCompletionSource<string> _json = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string> Json => _json.Task;

        public void OnResult(Java.Lang.Object? result) =>
            _ = result is GetCredentialResponse { Credential: PublicKeyCredential signed }
                ? _json.TrySetResult(signed.AuthenticationResponseJson)
                : _json.TrySetException(new PasskeyException(PasskeyFailure.Failed, "other_credential"));

        public void OnError(Java.Lang.Object e)
        {
            // By name: the binding hands a Java exception over as a plain object, which no C# type pattern matches.
            var name = e.Class?.SimpleName;
            _ = _json.TrySetException(new PasskeyException(
                name switch
                {
                    nameof(GetCredentialCancellationException) => PasskeyFailure.Cancelled,
                    nameof(NoCredentialException) => PasskeyFailure.NoPasskey,
                    _ => PasskeyFailure.Failed,
                },
                name));
        }
    }
}
#endif
