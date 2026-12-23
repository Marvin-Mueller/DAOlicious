#if ANDROID
using Android.App;
using Android.Content;
using Android.Media;
using DAOlicious.Web.Recipes;
using AndroidApp = Android.App.Application;
using AndroidUri = Android.Net.Uri;

namespace DAOlicious.App.Timers;

/// <content>
/// Android: a countdown among the notifications while the timer runs, and an exact alarm that turns it
/// into the ring.
/// </content>
public sealed partial class TimerAlarms
{
    /// <summary>A channel keeps its sound for good once it was created; another sound needs another id.</summary>
    private const string Channel = "cook-timers";
    /// <summary>A channel of its own: the countdown is silent, and can be switched off without losing the ring.</summary>
    private const string RunningChannel = "cook-timers-running";
    private const string LabelKey = "label";
    private const string UrlKey = "url";
    private const PendingIntentFlags Flags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;

    private static Context Device => AndroidApp.Context;

    private static AlarmManager? Alarms => Device.GetSystemService(Context.AlarmService) as AlarmManager;

    private static NotificationManager? Notifications => Device.GetSystemService(Context.NotificationService) as NotificationManager;

    /// <summary>
    /// Opens the timer's page when the activity was started by a tap on its notification, not when the
    /// person came back through the recent apps: the system then hands over the old intent again.
    /// </summary>
    /// <param name="intent">What the activity was started with.</param>
    public void OpenFrom(Intent? intent)
    {
        if (intent?.GetStringExtra(UrlKey) is { } url && !intent.Flags.HasFlag(ActivityFlags.LaunchedFromHistory))
        {
            intent.RemoveExtra(UrlKey); // the activity keeps the intent and would open it again
            Tap(url);
        }
    }

    /// <summary>Shows the notification of a timer that has just ended.</summary>
    /// <param name="intent">The alarm's intent, see <see cref="RingAtAsync"/>.</param>
    public void Ring(Intent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        if (Notifications is not { } notifications)
        {
            return;
        }

        notifications.CreateNotificationChannel(NewChannel());
        using var notification = new Notification.Builder(Device, Channel)
            .SetSmallIcon(Resource.Drawable.bar_clock)
            .SetContentTitle(texts["Cook.Timer.Notify"])
            .SetContentText(intent.GetStringExtra(LabelKey))
            .SetCategory(Notification.CategoryAlarm)
            .SetContentIntent(OpenIntent(intent.Data, intent.GetStringExtra(UrlKey)))
            .SetAutoCancel(true)
            .Build();
        // The countdown goes in any case: a ring the person switched off would not replace it.
        notifications.Cancel(intent.DataString, 0);
        notifications.Notify(intent.DataString, 0, notification);
    }

    /// <summary>
    /// Shows the time left on the lock screen and among the notifications, from Android 16 QPR2 also in the
    /// status bar. The system counts by itself. Tag and id are those of the ring, so <see cref="Cancel"/> takes away whichever is there.
    /// </summary>
    /// <param name="alarm">The timer.</param>
    /// <param name="ring">The alarm's intent, see <see cref="RingIntent"/>.</param>
    private void ShowRunning(CookAlarm alarm, Intent ring)
    {
        if (Notifications is not { } notifications)
        {
            return;
        }

        notifications.CreateNotificationChannel(
            new NotificationChannel(RunningChannel, texts["Cook.Timers.Running"], NotificationImportance.Low));
        using var builder = new Notification.Builder(Device, RunningChannel);
        _ = builder.SetSmallIcon(Resource.Drawable.bar_clock)
            .SetContentTitle(alarm.Label)
            .SetVisibility(NotificationVisibility.Public) // only a step and its time, and the lock screen is the point
            .SetWhen(alarm.End)
            .SetShowWhen(true)
            .SetUsesChronometer(true)
            .SetChronometerCountDown(true)
            .SetOngoing(true)
            .SetContentIntent(OpenIntent(ring.Data, alarm.Url));
        if (OperatingSystem.IsAndroidVersionAtLeast(36, 1))
        {
            _ = builder.SetRequestPromotedOngoing(true);
        }

        using var notification = builder.Build();
        notifications.Notify(ring.DataString, 0, notification);
    }

    private NotificationChannel NewChannel()
    {
        var channel = new NotificationChannel(Channel, texts["Cook.Timers"], NotificationImportance.High);
        // The volume of the alarm clock: a timer is wanted, also while the ringer is quiet.
        using var asAlarm = new AudioAttributes.Builder()
            .SetUsage(AudioUsageKind.Alarm)!
            .SetContentType(AudioContentType.Sonification)!
            .Build();
        channel.SetSound(AndroidUri.Parse($"android.resource://{Device.PackageName}/raw/timer"), asAlarm);
        channel.EnableVibration(true);
        channel.SetVibrationPattern([0, 400, 200, 400, 200, 400]);
        return channel;
    }

    private static bool RingsOnTime => !OperatingSystem.IsAndroidVersionAtLeast(31) || Alarms?.CanScheduleExactAlarms() == true;

    private static partial void Cancel(CookAlarm alarm)
    {
        using var intent = RingIntent(alarm.Id);
        if (PendingIntent.GetBroadcast(Device, 0, intent, Flags) is { } pending)
        {
            Alarms?.Cancel(pending);
        }

        Notifications?.Cancel(intent.DataString, 0);
    }

    private static async partial Task<bool> AskAsync()
    {
        _ = await Permissions.RequestAsync<Permissions.PostNotifications>();
        return IsAllowed;
    }

    private static bool IsAllowed => Notifications?.AreNotificationsEnabled() == true;

    /// <summary>The person can silence the channel alone; before the first ring there is none yet.</summary>
    private static partial Task<CookAlarmsHeard> HeardAsync() => Task.FromResult(new CookAlarmsHeard(
        Notification: RingsOnTime && IsAllowed
            && Notifications?.GetNotificationChannel(Channel) is null or { Importance: >= NotificationImportance.Default, Sound: not null },
        SystemAlarm: false));

    private partial Task<CookAlarmBy?> RingAtAsync(CookAlarm alarm)
    {
        using var intent = RingIntent(alarm.Id);
        _ = intent.PutExtra(LabelKey, alarm.Label).PutExtra(UrlKey, alarm.Url);
        if (Alarms is not { } alarms || PendingIntent.GetBroadcast(Device, 0, intent, Flags) is not { } ring)
        {
            return Task.FromResult<CookAlarmBy?>(null);
        }

        // Before the alarm: a short timer's ring must not be covered.
        try
        {
            ShowRunning(alarm, intent);
        }
        catch (Java.Lang.RuntimeException e)
        {
            // The ring matters more than the countdown.
            _ = Android.Util.Log.Warn(nameof(TimerAlarms), e, "No countdown for a running timer");
        }

        try
        {
            SetAlarm(alarms, alarm, intent, ring);
        }
        catch (Java.Lang.RuntimeException)
        {
            // Without an alarm the timer is not on the known list, so nothing would ever take the countdown away.
            Cancel(alarm);
            throw;
        }

        return Task.FromResult<CookAlarmBy?>(CookAlarmBy.Notification);
    }

    private static void SetAlarm(AlarmManager alarms, CookAlarm alarm, Intent intent, PendingIntent ring)
    {
        if (RingsOnTime)
        {
            // The only alarm that a sleeping phone never holds back.
            alarms.SetAlarmClock(new AlarmManager.AlarmClockInfo(alarm.End, OpenIntent(intent.Data, alarm.Url)), ring);
        }
        else
        {
            alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, alarm.End, ring);
        }
    }

    /// <summary>The address in the data tells the timers apart; extras do not count when intents are compared.</summary>
    /// <param name="id">The timer.</param>
    private static Intent RingIntent(string id) =>
        new Intent(Device, typeof(TimerAlarmReceiver)).SetData(AndroidUri.Parse($"cook-timer:{id}"));

    /// <summary>A tap that opens a page of the app, see <see cref="OpenFrom"/>; the widgets use it too.</summary>
    /// <param name="timer">What was tapped; tells the taps apart.</param>
    /// <param name="url">The page.</param>
    internal static PendingIntent? OpenIntent(AndroidUri? timer, string? url)
    {
        using var intent = new Intent(Device, typeof(MainActivity));
        _ = intent.SetData(timer).PutExtra(UrlKey, url).AddFlags(
            ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop); // back to the one open activity, also from a browser page above it
        return PendingIntent.GetActivity(Device, 0, intent, Flags);
    }
}

/// <summary>Woken by the system when a timer ends, also when the app is no longer running.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class TimerAlarmReceiver : BroadcastReceiver
{
    /// <inheritdoc />
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent is not null)
        {
            IPlatformApplication.Current?.Services.GetService<TimerAlarms>()?.Ring(intent);
        }
    }
}
#endif
