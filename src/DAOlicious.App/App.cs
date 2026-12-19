using Microsoft.AspNetCore.Components.WebView.Maui;

namespace DAOlicious.App;

/// <summary>The MAUI application: one window with one web view that hosts the Razor UI.</summary>
public sealed class App : Application
{
    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var view = new BlazorWebView { HostPage = "wwwroot/index.html" };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Components.Routes) });
        return new Window(new ContentPage { Content = view }) { Title = "DAOlicious" };
    }
}
