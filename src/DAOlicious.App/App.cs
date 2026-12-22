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
        _ = ProbeAsync();
        Connectivity.Current.ConnectivityChanged += (_, e) =>
        {
            if (e.NetworkAccess == NetworkAccess.Internet)
            {
                _ = household.RefreshAsync(recipesOnlyWhenOld: true);
            }
        };
    }

    private async Task ProbeAsync()
    {
        await Task.Delay(5000);
        string text;
        try
        {
            var store = IPlatformApplication.Current!.Services.GetRequiredService<IHealthStore>();
            var meal = new DAOlicious.Data.HealthMeal("probe", DateTimeOffset.Now, "Suppe", 420, 12, 45, 18, 8, 9, 6, 600);
            text = $"{store.App} before: {await store.RemoveAsync("probe")}";
            text += $" write: {await store.WriteAsync(meal)} again: {await store.WriteAsync(meal)} remove: {await store.RemoveAsync("probe")} gone: {await store.RemoveAsync("probe")}";
        }
#pragma warning disable
        catch (Exception e)
        {
            text = e.ToString();
        }

#if IOS
        text += " " + DAOlicious.App.Health.HealthStore.PROBE;
#endif
        Console.Error.WriteLine("@@probe " + text);
        await MainThread.InvokeOnMainThreadAsync(() => Windows[0].Page!.DisplayAlertAsync("Probe", text, "OK"));
    }

    /// <inheritdoc />
    protected override void OnResume() => _ = household.RefreshAsync(recipesOnlyWhenOld: true);

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var shell = new AppShell(texts, colors, photos);
        shell.Loaded += (_, _) => alarms.OpenWith(shell.OpenLinkAsync);
        return new Window(shell) { Title = "DAOlicious" };
    }
}
