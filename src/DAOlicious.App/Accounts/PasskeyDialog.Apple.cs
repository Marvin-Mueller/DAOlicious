#if IOS || MACCATALYST
using AuthenticationServices;
using DAOlicious.App.Core;
using Foundation;
using UIKit;

namespace DAOlicious.App.Accounts;

/// <summary>Apple's passkey sheet (AuthenticationServices).</summary>
internal sealed class PasskeyDialog : IPasskeyDialog
{
    /// <inheritdoc/>
    public Task<string> AssertAsync(string optionsJson, CancellationToken cancel = default) =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var window = Platform.GetCurrentUIViewController()?.View?.Window
                ?? throw new PasskeyException(PasskeyFailure.Failed, "no_window");
            var asked = PasskeyRequest.Parse(optionsJson, SignInSetup.Server.Host);
            using var provider = new ASAuthorizationPlatformPublicKeyCredentialProvider(asked.RelyingParty);
            using var request = provider.CreateCredentialAssertionRequest(Data(asked.Challenge));
            request.PlatformAllowedCredentials =
                [.. asked.AllowedCredentials.Select(id => new ASAuthorizationPlatformPublicKeyCredentialDescriptor(Data(id)))];
            request.UserVerificationPreference = new NSString(asked.UserVerification);

            using var controller = new ASAuthorizationController([request]);
            using var sheet = new Sheet(window);
            controller.Delegate = sheet;
            controller.PresentationContextProvider = sheet;
            await using var stop = cancel.Register(() => MainThread.BeginInvokeOnMainThread(controller.Cancel));
            controller.PerformRequests();
            return (await sheet.Answer).ToJson();
        });

    private static NSData Data(ReadOnlyMemory<byte> bytes) => NSData.FromArray(bytes.ToArray());

    /// <summary>Shows the sheet over the app's window and hands over its answer.</summary>
    private sealed class Sheet(UIWindow window) : ASAuthorizationControllerDelegate, IASAuthorizationControllerPresentationContextProviding
    {
        private readonly TaskCompletionSource<PasskeyAssertion> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<PasskeyAssertion> Answer => _answer.Task;

        public UIWindow GetPresentationAnchor(ASAuthorizationController controller) => window;

        public override void DidComplete(ASAuthorizationController controller, ASAuthorization authorization) =>
            _ = authorization.GetCredential<ASAuthorizationPlatformPublicKeyCredentialAssertion>() is { } signed
                ? _answer.TrySetResult(new PasskeyAssertion(
                    signed.CredentialId.ToArray(),
                    signed.RawClientDataJson.ToArray(),
                    signed.RawAuthenticatorData.ToArray(),
                    signed.Signature.ToArray(),
                    signed.UserId.ToArray()))
                : _answer.TrySetException(new PasskeyException(PasskeyFailure.Failed, "other_credential"));

        public override void DidComplete(ASAuthorizationController controller, NSError error) =>
            _answer.TrySetException(new PasskeyException(
                (ASAuthorizationError)(long)error.Code == ASAuthorizationError.Canceled ? PasskeyFailure.Cancelled : PasskeyFailure.Failed,
                $"{error.Domain} {error.Code}"));
    }
}
#endif
