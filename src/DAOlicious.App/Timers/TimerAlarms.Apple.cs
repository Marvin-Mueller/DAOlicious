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
        ProbeLog.Add("asking");
        var (granted, error) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound | UNAuthorizationOptions.Provisional);
        ProbeLog.Add($"asked {granted} {error?.LocalizedDescription} main {MainThread.IsMainThread}");
        return granted;
    }

    private static async partial Task<bool> IsAllowedAsync()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();
        return settings.AuthorizationStatus is UNAuthorizationStatus.Authorized or UNAuthorizationStatus.Provisional;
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
        ProbeLog.Add($"added {alarm.Id}");
    }

    private static void Say(Action<UNNotificationPresentationOptions> done, UNNotificationPresentationOptions options)
    {
        ProbeLog.Add($"presented with {options}");
        done(options);
    }

    private static readonly List<string> ProbeLog = [];

    /// <summary>Probe.</summary>
    /// <param name="shell">Shell.</param>
    public async Task ProbeAsync(AppShell shell)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        ProbeLog.Add($"probe starts, loaded {shell.IsLoaded}, open handler {_open is not null}");
        try
        {
            async Task<string> Js(string code)
            {
                return (shell.CurrentPage as FramePage)?.WebView.Handler?.PlatformView is WebKit.WKWebView view
                    ? (await view.EvaluateJavaScriptAsync(code))?.ToString() ?? "null"
                    : "no view";
            }

            async Task Counts(string at)
            {
                ProbeLog.Add($"{at}: known {Preferences.Default.Get(StoreKey, "")} page {(shell.CurrentPage as FramePage)?.WebView.Address.Path} rings {await Js("String(daoCook.timers().map(t => t.label + ':' + t.rung + ':' + daoTimerAlarms.rings(t)))")}");
                try
                {
                    var pending = await UNUserNotificationCenter.Current.GetPendingNotificationRequestsAsync().WaitAsync(TimeSpan.FromSeconds(1.5));
                    var shown = await UNUserNotificationCenter.Current.GetDeliveredNotificationsAsync().WaitAsync(TimeSpan.FromSeconds(1.5));
                    ProbeLog.Add($"{at}: pending {pending.Length} delivered {shown.Length} path {(shell.CurrentPage as FramePage)?.WebView.Address.Path} store {Preferences.Default.Get(StoreKey, "")}");
                }
                catch (TimeoutException)
                {
                    ProbeLog.Add($"{at}: the centre does not answer");
                }
            }

            ProbeLog.Add($"sound {NSBundle.MainBundle.PathForResource("timer", "wav")}");
            await shell.OpenLinkAsync("/recipe/demo-1/cook");
            ProbeLog.Add($"opened {since.ElapsedMilliseconds}");
            for (var i = 0; i < 40 && await Js("String(!!window.daoTimerAlarms && !!document.querySelector('[data-cook]'))") != "true"; i++)
            {
                await Task.Delay(250);
            }

            ProbeLog.Add($"page ready {since.ElapsedMilliseconds}");
            await Task.Delay(200);
            ProbeLog.Add("start " + await Js("daoCook.startTimer({seconds:2,label:'probe one',step:'schritt-1'});'ok'"));
            await Task.Delay(1000);
            await Counts("A running on page");
            await Task.Delay(2200);
            await Counts("A after ring on page");
            ProbeLog.Add("timers " + await Js("localStorage.getItem('dao-cook-timers')"));
            _ = await Js("daoCook.startTimer({seconds:2,label:'probe two',step:'schritt-1'});'ok'");
            await Task.Delay(300);
            await shell.OpenLinkAsync("/week");
            await Task.Delay(2600);
            await Counts("B after ring elsewhere");
            Tap("/recipe/demo-1/cook#schritt-1");
            await Task.Delay(3000);
            await Counts("C after tap");
            ProbeLog.Add("hash " + await Js("location.pathname + location.hash + ' ' + document.querySelector('[data-step].is-current')?.id + ' timers ' + localStorage.getItem('dao-cook-timers')"));
        }
        catch (Exception e)
        {
            ProbeLog.Add("failed " + e);
        }

        await DumpAsync($"done {since.ElapsedMilliseconds}");
    }

    /// <summary>Probe.</summary>
    /// <param name="shell">Shell.</param>
    public async Task WatchAsync(AppShell shell)
    {
        ProbeLog.Add("window");
        _ = Task.Run(async () =>
        {
            await Task.Delay(24000);
            var alive = await Task.WhenAny(MainThread.InvokeOnMainThreadAsync(() => 1), Task.Delay(1000)) is Task<int>;
            ProbeLog.Add($"main thread alive {alive}");
            await DumpAsync("watchdog");
        });
        shell.Loaded += (_, _) => ProbeLog.Add("loaded event");
        await Task.Delay(5000);
        await ProbeAsync(shell);
    }

    private static async Task DumpAsync(string why)
    {
        foreach (var line in ProbeLog.Append(why).ToList())
        {
            await Console.Error.WriteLineAsync("PROBE " + line);
        }

        await Task.Delay(300);
        Environment.Exit(3);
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
            Say(completionHandler, Shell.Current?.CurrentPage is FramePage page && CookAlarms.ShownOn(page.WebView.Address.Path)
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
