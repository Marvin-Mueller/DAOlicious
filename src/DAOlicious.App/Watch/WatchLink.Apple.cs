#if IOS
using Foundation;
using WatchConnectivity;

namespace DAOlicious.App.Watch;

/// <content>The connection to the paired Apple Watch.</content>
public sealed partial class WatchLink
{
    private const string StateKey = "state";
    private const string CommandKey = "command";
    private const string DoneKey = "done";

    /// <summary>Kept here, the session holds it only weakly.</summary>
    private SessionEvents? _events;

    /// <inheritdoc cref="IsSupported" />
    public static partial bool IsSupported => WCSession.IsSupported;

    /// <summary>Opens the connection; before the app has finished launching, because a tap on the watch can start it.</summary>
    public void Listen()
    {
        if (IsSupported)
        {
            _events = new SessionEvents(this);
            WCSession.DefaultSession.Delegate = _events;
            WCSession.DefaultSession.ActivateSession();
        }
    }

    private static partial bool Send(string state)
    {
        var session = WCSession.DefaultSession;
        if (session.ActivationState != WCSessionActivationState.Activated || !session.WatchAppInstalled)
        {
            return false;
        }

        using var message = Message(StateKey, new NSString(state));

        // The context waits for a watch app that is closed, but may take its time; an open one gets a message too.
        if (session.Reachable)
        {
            session.SendMessage(message, null, null);
        }

        return session.UpdateApplicationContext(message, out _);
    }

    private static NSDictionary<NSString, NSObject> Message(string key, NSObject value) => new(new NSString(key), value);

    /// <summary>Hears from the watch; the system calls on a thread of its own.</summary>
    /// <param name="link">The service it reports to.</param>
    private sealed class SessionEvents(WatchLink link) : WCSessionDelegate
    {
        /// <inheritdoc />
        public override void ActivationDidComplete(WCSession session, WCSessionActivationState activationState, NSError? error) =>
            ShowAgain();

        /// <summary>The watch app was installed, or another watch was put on.</summary>
        /// <param name="session">The connection.</param>
        public override void SessionWatchStateDidChange(WCSession session) => ShowAgain();

        /// <inheritdoc />
        public override void DidBecomeInactive(WCSession session)
        {
            // Nothing to finish: the next watch gets everything anew.
        }

        /// <inheritdoc />
        public override void DidDeactivate(WCSession session) => session.ActivateSession();

        /// <inheritdoc />
        public override void DidReceiveMessage(
            WCSession session, NSDictionary<NSString, NSObject> message, WCSessionReplyHandler replyHandler)
        {
            var command = message[new NSString(CommandKey)]?.ToString();
            _ = MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var done = command is not null && await link.RunAsync(command);
                using var reply = Message(DoneKey, NSNumber.FromBoolean(done));
                replyHandler(reply);
            });
        }

        private void ShowAgain() => MainThread.BeginInvokeOnMainThread(() =>
        {
            link._shown = null;
            link.Show();
        });
    }
}
#endif
