using DAOlicious.App.Frame;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App;

/// <summary>The MAUI application: one window with the native frame (ADR 0088).</summary>
/// <param name="texts">Tab names in the device's language.</param>
/// <param name="colors">The frame's colours, from the web app's tokens.</param>
public sealed class App(Texts texts, FrameColors colors) : Application
{
    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new AppShell(texts, colors)) { Title = "DAOlicious" };
}
