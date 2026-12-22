#if IOS || MACCATALYST
using DAOlicious.App.Frame;
using DAOlicious.Web.Recipes;
using Foundation;
using UserNotifications;

namespace DAOlicious.App.Timers;

/// <content>Local notifications of iPhone, iPad and Mac.</content>
public sealed partial class TimerAlarms
{
    private const string UrlKey = "url";

    /// <summary>Kept here, the notification centre holds it only weakly.</summary>
    private NotificationTaps? _taps;

    /// <summary>Takes over taps and rings; before the app has finished launching, or a tap that started it is lost.</summary>
    public void Listen()
    {
        _taps = new NotificationTaps(this);
        UNUserNotificationCenter.Current.Delegate = _taps;
    }

    private static partial bool RingsOnTime => true;

    private static partial void Cancel(string id)
    {
        string[] ids = [RequestId(id)];
        UNUserNotificationCenter.Current.RemovePendingNotificationRequests(ids);
        UNUserNotificationCenter.Current.RemoveDeliveredNotifications(ids);
    }

    private static async partial Task<bool> AskAsync()
    {
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
        return granted;
    }

    private static async partial Task<bool> IsHeardAsync()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();
        return settings is { AuthorizationStatus: UNAuthorizationStatus.Authorized, SoundSetting: UNNotificationSetting.Enabled };
    }

    private async partial Task RingAtAsync(CookAlarm alarm)
    {
        using var content = new UNMutableNotificationContent
        {
            Title = texts["Cook.Timer.Notify"],
            Body = alarm.Label,
            Sound = UNNotificationSound.GetSound("timer.wav"),
            UserInfo = NSDictionary.FromObjectAndKey(new NSString(alarm.Url), new NSString(UrlKey)),
        };
        var seconds = (DateTimeOffset.FromUnixTimeMilliseconds(alarm.End) - DateTimeOffset.UtcNow).TotalSeconds;
        // The trigger refuses zero, and the permission question may have taken its time.
        using var trigger = UNTimeIntervalNotificationTrigger.CreateTrigger(Math.Max(seconds, 0.1), repeats: false);
        using var request = UNNotificationRequest.FromIdentifier(RequestId(alarm.Id), content, trigger);
        await UNUserNotificationCenter.Current.AddNotificationRequestAsync(request);
    }

    private static string RequestId(string id) => $"cook-timer-{id}";

    /// <summary>Hears about taps, and about rings while the app is open.</summary>
    /// <param name="alarms">The service the taps go to.</param>
    private sealed class NotificationTaps(TimerAlarms alarms) : UNUserNotificationCenterDelegate
    {
        /// <inheritdoc />
        public override void WillPresentNotification(
            UNUserNotificationCenter center,
            UNNotification notification,
            Action<UNNotificationPresentationOptions> completionHandler)
        {
            // The page shows the finished timer large, a banner on top would only cover it.
            completionHandler(Shell.Current?.CurrentPage is FramePage page && CookAlarms.ShownOn(page.WebView.Address.Path)
                ? UNNotificationPresentationOptions.Sound
                : UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List | UNNotificationPresentationOptions.Sound);
        }

        /// <inheritdoc />
        public override void DidReceiveNotificationResponse(
            UNUserNotificationCenter center,
            UNNotificationResponse response,
            Action completionHandler)
        {
            if (response.IsDefaultAction && response.Notification.Request.Content.UserInfo[UrlKey] is NSString url)
            {
                alarms.Tap(url.ToString());
            }

            completionHandler();
        }
    }
}
#endif
