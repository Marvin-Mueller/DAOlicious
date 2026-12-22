using DAOlicious.App.Frame;
using DAOlicious.App.Timers;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App;

/// <summary>The MAUI application: one window with the native frame (ADR 0088).</summary>
/// <param name="texts">Tab names in the device's language.</param>
/// <param name="colors">The frame's colours, from the web app's tokens.</param>
/// <param name="alarms">Cooking timers as notifications.</param>
public sealed class App(Texts texts, FrameColors colors, TimerAlarms alarms) : Application
{
    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var shell = new AppShell(texts, colors);
        shell.Loaded += (_, _) => alarms.OpenWith(shell.OpenLinkAsync);
#if IOS
        shell.Loaded += (_, _) => _ = alarms.ProbeAsync(shell);
#endif
        var window = new Window(shell) { Title = "DAOlicious" };
        window.Activated += (_, _) => alarms.OnScreen = true;
        window.Stopped += (_, _) => alarms.OnScreen = false;
        window.Resumed += (_, _) => alarms.OnScreen = true;
        return window;
    }
}
