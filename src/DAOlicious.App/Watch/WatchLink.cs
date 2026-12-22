using DAOlicious.App.Components;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

namespace DAOlicious.App.Watch;

/// <summary>
/// Feeds the Apple Watch app with the recipe being cooked and the running timers, and hands what
/// was tapped there to the page that shows them. Every web view reports through its
/// <see cref="WatchPage"/>. Used on the main thread only, where web views live too.
/// </summary>
/// <param name="texts">The words on the watch, in the phone's language.</param>
/// <param name="colors">The accent colour.</param>
/// <param name="clock">Dates what is sent.</param>
public sealed partial class WatchLink(Texts texts, FrameColors colors, TimeProvider clock)
{
    private readonly List<WatchPage> _pages = [];

    /// <summary>Null until a page has reported: a tap on the watch can start the app without one, and nothing known is not nothing cooking.</summary>
    private IReadOnlyList<CookAlarm>? _timers;
    private string? _shown;
    private long _at;

    /// <summary>A web view started to show a page.</summary>
    /// <param name="page">Its link.</param>
    public void Add(WatchPage page) => _pages.Add(page);

    /// <summary>A web view ended; with it the recipe it cooked.</summary>
    /// <param name="page">Its link.</param>
    public void Remove(WatchPage page)
    {
        _ = _pages.Remove(page);
        Show();
    }

    /// <summary>The timers changed; they are the same for all web views.</summary>
    /// <param name="timers">The page's timers, as JSON.</param>
    public void ShowTimers(string timers)
    {
        _timers = CookAlarms.Read(timers);
        Show();
    }

    /// <summary>Sends the current state, unless the watch already has it.</summary>
    public void Show()
    {
        if (_timers is null)
        {
            return;
        }

        var cooking = _pages.LastOrDefault(page => page.Cooking is not null)?.Cooking;
        var state = new WatchState(0, cooking, _timers, Words(), colors.Accent.Dark);
        var content = state.Write();
        if (content == _shown)
        {
            return;
        }

        // The watch only takes a newer state, and two changes can fall into one millisecond.
        _at = Math.Max(clock.GetUtcNow().ToUnixTimeMilliseconds(), _at + 1);
        if (Send((state with { At = _at }).Write()))
        {
            _shown = content;
        }
    }

    /// <summary>Does what was tapped on the watch, on the newest page that can.</summary>
    /// <param name="command">The watch's command, understood by <c>wwwroot/watch-link.js</c>.</param>
    /// <returns>False when no open page could do it.</returns>
    public async Task<bool> RunAsync(string command)
    {
        foreach (var page in _pages.AsEnumerable().Reverse().ToList())
        {
            if (await page.RunAsync(command))
            {
                return true;
            }
        }

        return false;
    }

    private WatchWords Words() => new(
        texts["Cook.Timers"],
        texts["Cook.Timer.Done"],
        texts["Cook.Timer.Plus"],
        texts["Cook.Timer.Cancel"],
        texts["Cook.Timer.Dismiss"],
        texts["Watch.NoPhone"],
        texts["Watch.Empty"]);

    /// <summary>True where the phone can be paired with an Apple Watch.</summary>
    public static partial bool IsSupported { get; }

    /// <summary>Hands the state to the system; false when there is no watch to take it.</summary>
    /// <param name="state">The state as JSON.</param>
    private static partial bool Send(string state);
}
