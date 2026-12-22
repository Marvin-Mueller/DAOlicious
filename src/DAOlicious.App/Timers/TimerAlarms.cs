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
    /// <returns>Ids of the timers the system rings for; the page rings for the others.</returns>
    [JSInvokable]
    public async Task<IReadOnlyList<string>> SetAsync(string timers)
    {
        await _gate.WaitAsync();
        try
        {
            var known = CookAlarms.Read(Preferences.Default.Get(StoreKey, ""));
            var changes = CookAlarms.Plan(known, CookAlarms.Read(timers), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            foreach (var id in changes.Cancel)
            {
                Cancel(id);
            }

            // Asked when the first timer starts, where the reason is plain to see.
            var allowed = changes.Set.Count > 0 ? await AskAsync() : await IsAllowedAsync();
            if (allowed)
            {
                foreach (var alarm in changes.Set)
                {
                    await RingAtAsync(alarm);
                }
            }

            IReadOnlyList<CookAlarm> ringing = allowed ? changes.Known : [.. changes.Known.Except(changes.Set)];
            Preferences.Default.Set(StoreKey, CookAlarms.Write(ringing));
            return allowed ? IdsOf(ringing) : [];
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Ids of the timers the system rings for, as far as the person still lets it.</summary>
    [JSInvokable]
    public async Task<IReadOnlyList<string>> RingingAsync() =>
        await IsAllowedAsync() ? IdsOf(CookAlarms.Read(Preferences.Default.Get(StoreKey, ""))) : [];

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

    /// <summary>None when the system may ring late: then the page must ring as well.</summary>
    /// <param name="alarms">The alarms the device has.</param>
    private static IReadOnlyList<string> IdsOf(IReadOnlyList<CookAlarm> alarms) => RingsOnTime ? [.. alarms.Select(alarm => alarm.Id)] : [];

    private static partial bool RingsOnTime { get; }

    private static partial void Cancel(string id);

    private static partial Task<bool> AskAsync();

    private static partial Task<bool> IsAllowedAsync();

    private partial Task RingAtAsync(CookAlarm alarm);
}
