#if IOS
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;
using Foundation;
using Microsoft.Maui.LifecycleEvents;
using UIKit;

namespace DAOlicious.App.Timers;

/// <summary>
/// The system's own countdown on the lock screen and in the Dynamic Island, which also rings past the
/// silent switch and a Focus (AlarmKit, iOS 26.1). AlarmKit is Swift only; <c>native/apple/Phone</c> is the
/// other end of these functions and draws the countdown.
/// </summary>
internal static partial class LockScreenTimers
{
    /// <summary>The framework is linked into the app itself.</summary>
    private const string Library = "__Internal";

    /// <summary>Same as in <c>AppLink.swift</c>.</summary>
    private const string LinkScheme = "daolicious";

    /// <summary>True when the system has such alarms.</summary>
    public static bool IsAvailable => OperatingSystem.IsIOSVersionAtLeast(26, 1);

    /// <summary>True when the person allows this app to set them.</summary>
    public static bool IsAllowed => IsAvailable && Allowed();

    /// <summary>Asks for the permission; answers at once when the person was asked before.</summary>
    /// <returns><see cref="SystemAnswer.None"/> when the question failed.</returns>
    public static unsafe Task<SystemAnswer> AskAsync()
    {
        var (answer, context) = Expect();
        Ask(context, &Answer);
        return answer;
    }

    /// <summary>Starts the countdown.</summary>
    /// <param name="alarm">The timer.</param>
    /// <returns>Not <see cref="SystemAnswer.Yes"/> when the system refuses, for example because too many alarms are set.</returns>
    public static unsafe Task<SystemAnswer> StartAsync(CookAlarm alarm)
    {
        var tint = IPlatformApplication.Current!.Services.GetRequiredService<FrameColors>().Accent;
        var seconds = (DateTimeOffset.FromUnixTimeMilliseconds(alarm.End) - DateTimeOffset.UtcNow).TotalSeconds;
        var (answer, context) = Expect();
        Start(Name(CookAlarms.Key(alarm)), alarm.Label, alarm.Url, tint.Light, tint.Dark, Math.Max(seconds, 1), context, &Answer);
        return answer;
    }

    /// <summary>Takes the countdown away, or ends its ring.</summary>
    /// <param name="key">The ring, see <see cref="CookAlarms.Key"/>.</param>
    public static void Cancel(Guid key)
    {
        if (IsAvailable)
        {
            CancelAlarm(Name(key));
        }
    }

    /// <summary>Opens the page of a tapped countdown or home screen widget, also when the tap has started the app.</summary>
    /// <param name="builder">The app being built.</param>
    public static MauiAppBuilder OpenTappedLinks(this MauiAppBuilder builder) =>
        builder.ConfigureLifecycleEvents(events => events.AddiOS(ios => ios
            .SceneWillConnect((_, _, options) => Open(options.UrlContexts))
            .SceneOpenUrl((_, contexts) => Open(contexts))));

    private static bool Open(NSSet<UIOpenUrlContext>? contexts)
    {
        if (contexts?.ToArray().Select(context => context.Url).FirstOrDefault(url => url.Scheme == LinkScheme) is not { AbsoluteString: { } link })
        {
            return false;
        }

        IPlatformApplication.Current?.Services.GetService<TimerAlarms>()?.Tap(new Uri(link).GetComponents(
            UriComponents.PathAndQuery | UriComponents.Fragment, UriFormat.UriEscaped));
        return true;
    }

    private static string Name(Guid key) => key.ToString("D");

    private static (Task<SystemAnswer> Answer, nint Context) Expect()
    {
        // The answer comes on a thread of the system's, where nothing of the app may run on.
        var source = new TaskCompletionSource<SystemAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);
        return (source.Task, GCHandle.ToIntPtr(GCHandle.Alloc(source)));
    }

    /// <summary>Called by Swift with the system's answer.</summary>
    /// <param name="context">What <see cref="Expect"/> gave.</param>
    /// <param name="answer">A <see cref="SystemAnswer"/>, numbered as in <c>Alarms.swift</c>.</param>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Answer(nint context, int answer)
    {
        var handle = GCHandle.FromIntPtr(context);
        var source = (TaskCompletionSource<SystemAnswer>?)handle.Target;
        handle.Free();
        _ = source?.TrySetResult((SystemAnswer)answer);
    }

    [LibraryImport(Library, EntryPoint = "dao_timers_allowed")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool Allowed();

    [LibraryImport(Library, EntryPoint = "dao_timers_ask")]
    private static unsafe partial void Ask(nint context, delegate* unmanaged[Cdecl]<nint, int, void> answer);

    [LibraryImport(Library, EntryPoint = "dao_timers_start", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial void Start(
        string id,
        string label,
        string path,
        string tintLight,
        string tintDark,
        double seconds,
        nint context,
        delegate* unmanaged[Cdecl]<nint, int, void> answer);

    [LibraryImport(Library, EntryPoint = "dao_timers_cancel", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void CancelAlarm(string id);
}
#endif
