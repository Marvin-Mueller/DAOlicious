using DAOlicious.App.Core;
using Microsoft.AspNetCore.Components.WebView.Maui;

namespace DAOlicious.App.Frame;

/// <summary>A web view that renders one route of the shared components.</summary>
public sealed class FrameWebView : BlazorWebView
{
    /// <summary>Creates a web view that shows what <paramref name="address"/> says.</summary>
    /// <param name="address">The route to show, may still be empty.</param>
    /// <param name="photos">The recipe pictures on the device.</param>
    public FrameWebView(FrameAddress address, DevicePhotos photos)
    {
        Address = address;
        HostPage = "wwwroot/index.html";
        RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(Components.Routes),
            Parameters = new Dictionary<string, object?> { [nameof(Components.Routes.Address)] = address },
        });
        WebResourceRequested += (_, request) => AnswerPhoto(request, photos);
    }

    /// <summary>The route it shows.</summary>
    public FrameAddress Address { get; }

    /// <summary>
    /// A recipe picture is no file of the app: its address is the web's, and the device answers it.
    /// An empty answer is a picture that cannot be read, which the page then leaves out.
    /// </summary>
    /// <param name="request">Any request of the web view.</param>
    /// <param name="photos">The recipe pictures on the device.</param>
    private static void AnswerPhoto(WebViewWebResourceRequestedEventArgs request, DevicePhotos photos)
    {
        var path = Uri.UnescapeDataString(request.Uri.AbsolutePath);
        if (DevicePhotos.TypeOf(path) is not { } type)
        {
            return;
        }

        request.Handled = true;
        // Not kept by the web view, which would also keep an empty answer.
        var headers = new Dictionary<string, string> { ["Content-Type"] = type, ["Cache-Control"] = "no-store" };
        request.SetResponse(200, "OK", headers, Task.Run(() => photos.OpenAsync(path)));
    }

    /// <summary>Ends the web view for good, once its page is gone.</summary>
    public void Release()
    {
#if IOS || MACCATALYST
        var native = Handler?.PlatformView as WebKit.WKWebView;
        Handler?.DisconnectHandler();
        native?.RemoveFromSuperview();
        native?.Dispose();
#else
        Handler?.DisconnectHandler();
#endif
    }
}
