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

    /// <summary>Long enough for a page transition to end before web views are started or thrown away.</summary>
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(600);

    private readonly Color _paperLight;
    private readonly Color _paperDark;
    private readonly List<FramePage> _pushed = [];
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
        Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(11), async () => await SpikeAsync());
#endif
    }

#if IOS
    private async Task SpikeAsync()
    {
        try
        {
            Shot("root");
            await PushAsync("/recipe/demo-2");
            await Task.Delay(4000);
            Shot("recipe");
            var window = UIKit.UIApplication.SharedApplication.ConnectedScenes.OfType<UIKit.UIWindowScene>().First().Windows[0];
            window.OverrideUserInterfaceStyle = UIKit.UIUserInterfaceStyle.Dark;
            await Task.Delay(700);
            Shot("dark");
            var controller = (CurrentPage.Handler as IPlatformViewHandler)?.ViewController;
            while (controller?.ParentViewController is { } parent and not UIKit.UINavigationController)
            {
                controller = parent;
            }

            Console.Error.WriteLine($"SPIKE info right={controller?.NavigationItem.RightBarButtonItems?.Length} toolbar={controller?.ToolbarItems?.Length} hidden={controller?.NavigationController?.ToolbarHidden} frame={controller?.NavigationController?.Toolbar.Frame} title={controller?.NavigationItem.Title}");
            if (controller?.NavigationItem.RightBarButtonItems?.FirstOrDefault()?.CustomView is UIKit.UIButton button)
            {
                button.PerformPrimaryAction();
                await Task.Delay(1500);
                Shot("menu");
            }

            _ = await Navigation.PopAsync();
            await Task.Delay(1500);
            Shot("back");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("SPIKE error " + e);
        }

        await Task.Delay(500);
        Environment.Exit(3);
    }

    private static void Draw(UIKit.UIWindow[] windows, CoreGraphics.CGRect bounds)
    {
        foreach (var window in windows)
        {
            _ = window.DrawViewHierarchy(bounds, true);
        }
    }

    private static void Shot(string name)
    {
        var windows = UIKit.UIApplication.SharedApplication.ConnectedScenes.OfType<UIKit.UIWindowScene>().First().Windows;
        var bounds = windows[0].Bounds;
        var renderer = new UIKit.UIGraphicsImageRenderer(bounds.Size, new UIKit.UIGraphicsImageRendererFormat { Scale = 1 });
        var data = renderer.CreateJpeg(0.45f, _ => Draw(windows, bounds));
        var text = Convert.ToBase64String(data.ToArray());
        for (var i = 0; i * 900 < text.Length; i++)
        {
            Console.Error.WriteLine($"SPIKE {name} {i:000} {text.Substring(i * 900, Math.Min(900, text.Length - (i * 900)))}");
        }
    }
#endif

    /// <summary>The frame's colours.</summary>
    public FrameColors Colors { get; }

    /// <summary>A started web view without a page, taken by the next push.</summary>
    private FrameWebView? Spare { get; set; }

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
                FrameAction.Push => PushAsync(path),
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

    private async Task PushAsync(string path)
    {
        var page = NewPage(TakeWebView(), path, isRoot: false, title: "");
        await Navigation.PushAsync(page);
        _pushed.Add(page);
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
        var page = new FramePage(webView, isRoot, Colors) { Title = title };
        page.SetAppThemeColor(BackgroundColorProperty, _paperLight, _paperDark);
        page.NavigatedTo += (_, _) => Dispatcher.DispatchDelayed(SettleDelay, () =>
        {
            ReleasePopped();
            WarmUp();
        });
        return page;
    }

    private FrameWebView NewWebView() => new(new FrameAddress(OpenAsync));

    private FrameWebView TakeWebView()
    {
        var webView = Spare ?? NewWebView();
        Spare = null;
        return webView;
    }

    /// <summary>
    /// Ends the web views of pages that left their stack. Each one is a process of its own on
    /// Apple platforms, which the garbage collector does not see the size of.
    /// </summary>
    private void ReleasePopped()
    {
        var alive = Items.SelectMany(item => item.Items).SelectMany(section => section.Stack).ToHashSet();
        foreach (var page in _pushed.Where(page => !alive.Contains(page)).ToList())
        {
            _ = _pushed.Remove(page);
            page.WebView.Release();
        }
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
