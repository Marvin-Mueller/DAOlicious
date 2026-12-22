using DAOlicious.App.Core;
using DAOlicious.App.Frame;
using DAOlicious.App.Timers;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App;

/// <summary>The MAUI application: one window with the native frame (ADR 0088).</summary>
/// <param name="texts">Tab names in the device's language.</param>
/// <param name="colors">The frame's colours, from the web app's tokens.</param>
/// <param name="session">The sign-in, read from the device's safe at the start.</param>
/// <param name="household">The household's data, brought up to date whenever the app or the connection comes back.</param>
/// <param name="photos">The recipe pictures on the device.</param>
/// <param name="alarms">Cooking timers as notifications.</param>
public sealed class App(Texts texts, FrameColors colors, AppSession session, HouseholdSync household, DevicePhotos photos, TimerAlarms alarms)
    : Application
{
    /// <inheritdoc />
    protected override void OnStart()
    {
        _ = session.RestoreAsync();
        Connectivity.Current.ConnectivityChanged += (_, e) =>
        {
            if (e.NetworkAccess == NetworkAccess.Internet)
            {
                _ = household.RefreshAsync(recipesOnlyWhenOld: true);
            }
        };
    }

    /// <inheritdoc />
    protected override void OnResume() => _ = household.RefreshAsync(recipesOnlyWhenOld: true);

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var shell = new AppShell(texts, colors, photos);
        Func<string, Task> open = shell.OpenLinkAsync;
        shell.Loaded += (_, _) => alarms.OpenWith(open);
        if (Environment.GetEnvironmentVariable("DAO_TIMER") is { } probe)
        {
            var end = DateTimeOffset.UtcNow.AddSeconds(int.Parse(probe, System.Globalization.CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
            shell.Loaded += async (_, _) =>
            {
                await Task.Delay(6000);
                try
                {
                    await alarms.SetAsync($$"""[{"id":"1","label":"Step 3: 12 minutes","end":{{end}},"url":"/recipe/demo-3"}]""");
                    File.WriteAllText("/tmp/probe/app.txt", "set; rings: " + string.Join(",", await alarms.RingingAsync()) + " stored " + Preferences.Default.Get("cook-alarms", "-"));
                }
                catch (Exception e)
                {
                    File.WriteAllText("/tmp/probe/app.txt", e.ToString());
                }
            };
        }

        var window = new Window(shell) { Title = "DAOlicious" };
        window.Destroying += (_, _) => alarms.CloseWith(open);
        return window;
    }
}
