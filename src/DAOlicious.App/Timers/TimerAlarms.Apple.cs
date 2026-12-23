#if IOS || MACCATALYST
using DAOlicious.App.Frame;
using DAOlicious.Web.Recipes;
using Foundation;
using UserNotifications;

namespace DAOlicious.App.Timers;

/// <content>
/// iPhone and iPad from iOS 26.1: the system's own alarms, see <c>LockScreenTimers</c>. Before that,
/// on the Mac and when the system refuses an alarm: local notifications.
/// </content>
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

    private static partial void Cancel(CookAlarm alarm)
    {
#if IOS
        LockScreenTimers.Cancel(CookAlarms.Key(alarm));
#endif
        string[] ids = [RequestId(alarm.Id)];
        UNUserNotificationCenter.Current.RemovePendingNotificationRequests(ids);
        UNUserNotificationCenter.Current.RemoveDeliveredNotifications(ids);
    }

#if IOS
    private static async partial Task<bool> AskAsync()
    {
        var alarms = LockScreenTimers.IsAvailable ? await LockScreenTimers.AskAsync() : SystemAnswer.None;
        return alarms is SystemAnswer.Yes || (CookAlarms.AsksForNotifications(alarms)
            ? await AskForNotificationsAsync()
            : await AreNotificationsAllowedAsync());
    }

    private static async partial Task<CookAlarmsHeard> HeardAsync() =>
        new(await AreNotificationsHeardAsync(), LockScreenTimers.IsAllowed);
#else
    private static partial Task<bool> AskAsync() => AskForNotificationsAsync();

    private static async partial Task<CookAlarmsHeard> HeardAsync() => new(await AreNotificationsHeardAsync(), SystemAlarm: false);
#endif

    private static async Task<bool> AskForNotificationsAsync()
    {
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
        return granted;
    }

#if IOS
    /// <summary>Also without sound: the page rings then, and the notification still shows elsewhere.</summary>
    private static async Task<bool> AreNotificationsAllowedAsync()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();
        return settings.AuthorizationStatus is UNAuthorizationStatus.Authorized;
    }
#endif

    private static async Task<bool> AreNotificationsHeardAsync()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();
        return settings is { AuthorizationStatus: UNAuthorizationStatus.Authorized, SoundSetting: UNNotificationSetting.Enabled };
    }

    private async partial Task<CookAlarmBy?> RingAtAsync(CookAlarm alarm)
    {
#if IOS
        if (LockScreenTimers.IsAllowed)
        {
            if (await LockScreenTimers.StartAsync(alarm) is SystemAnswer.Yes)
            {
                return CookAlarmBy.SystemAlarm;
            }

            if (!await AskForNotificationsAsync())
            {
                return null;
            }
        }
#endif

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
        return CookAlarmBy.Notification;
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
