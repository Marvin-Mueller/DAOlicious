using DAOlicious.App.Core;
using DAOlicious.App.Frame;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App;

/// <summary>The MAUI application: one window with the native frame (ADR 0088).</summary>
/// <param name="texts">Tab names in the device's language.</param>
/// <param name="colors">The frame's colours, from the web app's tokens.</param>
/// <param name="session">The sign-in, read from the device's safe at the start.</param>
/// <param name="recipes">The recipes on the device; created here, so they follow the sign-in from the start.</param>
public sealed class App(Texts texts, FrameColors colors, AppSession session, DeviceRecipes recipes) : Application
{
    /// <inheritdoc />
    protected override void OnStart() => _ = session.RestoreAsync();

    /// <inheritdoc />
    protected override void OnResume() => _ = recipes.RefreshAsync();

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new AppShell(texts, colors)) { Title = "DAOlicious" };
}
