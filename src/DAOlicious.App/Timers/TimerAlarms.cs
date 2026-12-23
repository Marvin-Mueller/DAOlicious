using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;
using Microsoft.JSInterop;

namespace DAOlicious.App.Timers;

/// <summary>
/// Rings the cooking timers as system notifications, so they are heard on another page, in another
/// app and on the lock screen. <c>wwwroot/timer-alarms.js</c> hands over the page's timers;
/// what changes is decided by <see cref="CookAlarms"/>.
/// </summary>
/// <param name="texts">The notification's words in the device's language.</param>
public sealed partial class TimerAlarms(Texts texts) : IDisposable
{
    /// <summary>Kept beyond the app's life: Android cannot be asked which alarms are set.</summary>
    private const string StoreKey = "cook-alarms";

    /// <summary>Two quick changes must not both start from the same known list.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Func<string, Task>? _open;
    private string? _tapped;

    /// <summary>Makes the alarms match the page's timers.</summary>
    /// <param name="timers">The page's timers, as JSON.</param>
    [JSInvokable]
    public async Task SetAsync(string timers)
    {
        await _gate.WaitAsync();
        try
        {
            var changes = CookAlarms.Plan(Known(), CookAlarms.Read(timers), Now);
            foreach (var alarm in changes.Cancel)
            {
                Cancel(alarm);
            }

            List<CookAlarm> set = [.. changes.Known.Except(changes.Set)];
            Remember(set);

            // Asked when the first timer starts, where the reason is plain to see.
            if (changes.Set.Count == 0 || !await AskAsync())
            {
                return;
            }

            // The page has rung for a timer that ended while the question was open.
            foreach (var alarm in changes.Set.Where(alarm => alarm.End > Now))
            {
                // Not on the list, so the page rings and the next change tries again.
                if (await RingAtAsync(alarm) is not { } by)
                {
                    continue;
                }

                // One by one: an alarm missing here after a failure could never be taken back.
                set.Add(alarm with { By = by });
                Remember(set);
            }
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>
    /// Ids of the timers the system rings for, as far as the person hears it; the page rings for the
    /// others.
    /// </summary>
    [JSInvokable]
    public async Task<IReadOnlyList<string>> RingingAsync() =>
        CookAlarms.RungByDevice(Known(), await HeardAsync());

    /// <summary>Says how a tapped notification's page is opened, once the frame can do it.</summary>
    /// <param name="open">Opens a path.</param>
    public void OpenWith(Func<string, Task> open)
    {
        ArgumentNullException.ThrowIfNull(open);
        _open = open;
        if (_tapped is { } path)
        {
            _tapped = null;
            _ = open(path);
        }
    }

    /// <summary>The frame's window is gone, on Android also while the app lives on; a tap then waits for the next one.</summary>
    /// <param name="open">What <see cref="OpenWith"/> got; a newer window's stays.</param>
    public void CloseWith(Func<string, Task> open)
    {
        if (_open == open)
        {
            _open = null;
        }
    }

    /// <summary>Opens the page of a tapped notification, now or as soon as the app has started.</summary>
    /// <param name="path">The timer's page.</param>
    public void Tap(string path)
    {
        if (_open is { } open)
        {
            MainThread.BeginInvokeOnMainThread(() => _ = open(path));
        }
        else
        {
            _tapped = path;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private static IReadOnlyList<CookAlarm> Known() => CookAlarms.Read(Preferences.Default.Get(StoreKey, ""));

    private static void Remember(IReadOnlyList<CookAlarm> alarms) => Preferences.Default.Set(StoreKey, CookAlarms.Write(alarms));

    private static partial void Cancel(CookAlarm alarm);

    private static partial Task<bool> AskAsync();

    private static partial Task<CookAlarmsHeard> HeardAsync();

    /// <summary>Hands one timer to the system. Null when nothing took it.</summary>
    /// <param name="alarm">The timer.</param>
    private partial Task<CookAlarmBy?> RingAtAsync(CookAlarm alarm);
}
