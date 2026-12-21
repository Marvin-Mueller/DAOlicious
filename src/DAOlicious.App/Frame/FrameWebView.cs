using Microsoft.AspNetCore.Components.WebView.Maui;

namespace DAOlicious.App.Frame;

/// <summary>A web view that renders one route of the shared components.</summary>
public sealed class FrameWebView : BlazorWebView
{
    /// <summary>Creates a web view that shows what <paramref name="address"/> says.</summary>
    /// <param name="address">The route to show, may still be empty.</param>
    public FrameWebView(FrameAddress address)
    {
        Address = address;
        HostPage = "wwwroot/index.html";
        RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Components.Routes),
            Parameters = new Dictionary<string, object?> { [nameof(Components.Routes.Address)] = address },
        });
    }

    /// <summary>The route it shows.</summary>
    public FrameAddress Address { get; }
}
