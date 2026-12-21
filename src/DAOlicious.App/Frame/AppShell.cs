using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// The app's native frame (ADR 0088): the four tabs with a navigation stack each. It carries out
/// what <see cref="AppRoutes"/> decides for a tapped link.
/// </summary>
public sealed class AppShell : Shell
{
    /// <summary>Pages the app does not render itself open here (ADR 0037, point 2).</summary>
    private static readonly Uri WebApp = new("https://daolicious.fly.dev/");

    /// <summary>Long enough for a page transition to end before the next web view starts.</summary>
    private static readonly TimeSpan WarmUpDelay = TimeSpan.FromMilliseconds(600);

    private readonly Color _paperLight;
    private readonly Color _paperDark;
    private bool _opening;

    /// <summary>Creates the tabs.</summary>
    /// <param name="texts">Tab names in the device's language.</param>
    /// <param name="colors">The frame's colours, from the web app's tokens.</param>
    public AppShell(Texts texts, FrameColors colors)
    {
        Colors = colors;
        (_paperLight, _paperDark) = (Color.FromArgb(colors.Background.Light), Color.FromArgb(colors.Background.Dark));
        FlyoutBehavior = FlyoutBehavior.Disabled;
#if ANDROID
        // Apple platforms keep the system's own bar material (AppleFrame.cs).
        Paint(BackgroundColorProperty, colors.Background);
        Paint(TabBarBackgroundColorProperty, colors.Background);
        Paint(ForegroundColorProperty, colors.Accent);
        Paint(TitleColorProperty, colors.Text);
        Paint(TabBarForegroundColorProperty, colors.Accent);
        Paint(TabBarTitleColorProperty, colors.Accent);
        Paint(TabBarUnselectedColorProperty, colors.TextQuiet);
#endif

        var bar = new TabBar();
        foreach (var tab in AppRoutes.Tabs)
        {
            var title = texts[tab.TextKey];
            bar.Items.Add(new ShellContent
            {
                Title = title,
                Icon = $"tab_{tab.Icon}.png",
                Route = RouteName(tab.Path),
                ContentTemplate = new DataTemplate(() => NewPage(NewWebView(), tab.Path, isRoot: true, title)),
            });
        }

        Items.Add(bar);
#if IOS
        _ = Spike.RunAsync(this);
#endif
    }

    /// <summary>The frame's colours.</summary>
    public FrameColors Colors { get; }

    /// <summary>A started web view without a page, taken by the next push.</summary>
    internal FrameWebView? Spare { get; private set; }

    private async Task OpenAsync(FrameAction action, string path)
    {
        // A second tap while the first one's page is still arriving.
        if (_opening)
        {
            return;
        }

        _opening = true;
        try
        {
            await (action switch
            {
                FrameAction.SwitchTab => SwitchTabAsync(path),
                FrameAction.Push => Navigation.PushAsync(NewPage(TakeWebView(), path, isRoot: false, title: "")),
                FrameAction.OpenBrowser => Browser.Default.OpenAsync(new Uri(WebApp, path), BrowserLaunchMode.SystemPreferred),
                FrameAction.Stay => Task.CompletedTask,
                _ => Task.CompletedTask,
            });
        }
        finally
        {
            _opening = false;
        }
    }

    private async Task SwitchTabAsync(string path)
    {
        await GoToAsync($"//{RouteName(AppRoutes.PathOnly(path))}");
        if (path.Contains('?', StringComparison.Ordinal) && CurrentPage is FramePage page)
        {
            page.WebView.Address.Show(path);
        }
    }

    private FramePage NewPage(FrameWebView webView, string path, bool isRoot, string title)
    {
        webView.Address.Show(path);
        var page = new FramePage(webView, isRoot) { Title = title };
        page.SetAppThemeColor(BackgroundColorProperty, _paperLight, _paperDark);
        page.NavigatedTo += (_, _) => Dispatcher.DispatchDelayed(WarmUpDelay, WarmUp);
        return page;
    }

    internal void DropSpare() => Spare = null;

    private FrameWebView NewWebView() => new(new FrameAddress(OpenAsync));

    private FrameWebView TakeWebView()
    {
        var webView = Spare ?? NewWebView();
        Spare = null;
        return webView;
    }

    /// <summary>
    /// Starts the spare web view off screen, so the next page shows without the start-up wait
    /// (ADR 0088, point 5). Not on Android: Shell gives every page a context of its own there, and
    /// MAUI starts a web view again when it moves to another context.
    /// </summary>
    private void WarmUp()
    {
#if IOS || MACCATALYST
        if (Spare is null && Handler?.MauiContext is { } context)
        {
            Spare = NewWebView();
            _ = Microsoft.Maui.Platform.ElementExtensions.ToHandler(Spare, context);
        }
#endif
    }

    private static string RouteName(string path) => path == "/" ? "recipes" : path.Trim('/');

#if ANDROID
    private void Paint(BindableProperty property, FrameColor color) =>
        this.SetAppThemeColor(property, Color.FromArgb(color.Light), Color.FromArgb(color.Dark));
#endif
}
