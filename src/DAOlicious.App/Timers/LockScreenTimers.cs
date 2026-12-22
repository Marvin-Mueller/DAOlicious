#if IOS || MACCATALYST
using System.Runtime.InteropServices;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;
#if IOS
using System.Runtime.CompilerServices;
using Foundation;
using Microsoft.Maui.LifecycleEvents;
using UIKit;
#endif

namespace DAOlicious.App.Timers;

/// <summary>
/// The system's own countdown on the lock screen and in the Dynamic Island, which also rings past the
/// silent switch and a Focus (AlarmKit, iOS 26.1). AlarmKit is Swift only; <c>native/apple/Phone</c> is the
/// other end of these functions and draws the countdown.
/// </summary>
internal static partial class LockScreenTimers
{
#if IOS
    /// <summary>The framework is linked into the app itself.</summary>
    private const string Library = "__Internal";

    /// <summary>Same as in <c>CookTimer.swift</c>.</summary>
    private const string LinkScheme = "daolicious";

    /// <summary>True when the system has such alarms.</summary>
    public static bool IsAvailable => OperatingSystem.IsIOSVersionAtLeast(26, 1);

    /// <summary>True when the person allows this app to set them.</summary>
    public static bool IsAllowed => IsAvailable && Allowed();

    /// <summary>Asks for the permission; answers at once when the person was asked before.</summary>
    public static unsafe Task<bool> AskAsync()
    {
        var (answer, context) = Expect();
        Ask(context, &Answer);
        return answer;
    }

    /// <summary>Starts the countdown.</summary>
    /// <param name="alarm">The timer.</param>
    /// <param name="tint">The colour of its icon, time and bar.</param>
    /// <returns>False when the system refuses, for example because too many alarms are set.</returns>
    public static unsafe Task<bool> StartAsync(CookAlarm alarm, FrameColor tint)
    {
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

    /// <summary>Opens the step of a tapped countdown, also when the tap has started the app.</summary>
    /// <param name="builder">The app being built.</param>
    public static MauiAppBuilder OpenTappedTimers(this MauiAppBuilder builder) =>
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

    private static (Task<bool> Answer, nint Context) Expect()
    {
        // The answer comes on a thread of the system's, where nothing of the app may run on.
        var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return (source.Task, GCHandle.ToIntPtr(GCHandle.Alloc(source)));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Answer(nint context, byte yes)
    {
        var handle = GCHandle.FromIntPtr(context);
        var source = (TaskCompletionSource<bool>?)handle.Target;
        handle.Free();
        _ = source?.TrySetResult(yes != 0);
    }

    [LibraryImport(Library, EntryPoint = "dao_timers_allowed")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool Allowed();

    [LibraryImport(Library, EntryPoint = "dao_timers_ask")]
    private static unsafe partial void Ask(nint context, delegate* unmanaged[Cdecl]<nint, byte, void> answer);

    [LibraryImport(Library, EntryPoint = "dao_timers_start", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial void Start(
        string id,
        string label,
        string path,
        string tintLight,
        string tintDark,
        double seconds,
        nint context,
        delegate* unmanaged[Cdecl]<nint, byte, void> answer);

    [LibraryImport(Library, EntryPoint = "dao_timers_cancel", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void CancelAlarm(string id);
#else
    // The Mac has no lock screen countdown for apps like this one; its notifications ring.
    public static bool IsAvailable => false;

    public static bool IsAllowed => false;

    public static Task<bool> AskAsync() => Task.FromResult(false);

    public static Task<bool> StartAsync(CookAlarm alarm, FrameColor tint) => Task.FromResult(false);

    public static void Cancel(Guid key)
    {
    }
#endif
}
#endif
