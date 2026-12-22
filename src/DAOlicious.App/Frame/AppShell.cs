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
    private readonly List<FrameSheet> _sheets = [];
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
        Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(11), () => _ = ProbeAsync());
    }

#if IOS
    private static readonly List<string> ProbeLines = [];
#endif

    private async Task ProbeAsync()
    {
#if IOS
        try
        {
            await OpenAsync(FrameAction.Push, "/recipe/demo-3");
            await Task.Delay(1500);
            await OpenAsync(AppRoutes.Decide("/recipe/demo-3", "/recipe/demo-3/why/1"), "/recipe/demo-3/why/1");
            await Task.Delay(2500);
            Snap("why");
            await OpenAsync(FrameAction.Present, "/recipe/demo-3/swap/1");
            await Task.Delay(2500);
            Snap("swap");
            ProbeLines.Add($"PROBE sheets open {_sheets.Count}");
            await OpenAsync(FrameAction.Push, "/recipe/demo-3");
            await Task.Delay(1000);
            ProbeLines.Add($"PROBE sheets left {_sheets.Count} path {(CurrentPage as FramePage)?.WebView.Address.Path} stack {Navigation.NavigationStack.Count}");
            await OpenAsync(FrameAction.Present, "/recipe/demo-4/why/1");
            await Task.Delay(1500);
            await OpenAsync(FrameAction.SwitchTab, "/week");
            await Task.Delay(1000);
            ProbeLines.Add($"PROBE tab sheets left {_sheets.Count} path {(CurrentPage as FramePage)?.WebView.Address.Path}");
        }
        catch (Exception e)
        {
            ProbeLines.Add("PROBE failed " + e);
        }

        foreach (var line in ProbeLines)
        {
            Console.Error.WriteLine(line);
        }

        Environment.Exit(1);
#else
        await Task.CompletedTask;
#endif
    }

#if IOS
    private static void Snap(string name)
    {
        var view = Platform.GetCurrentUIViewController()!.View!.Window!;
        var size = new CoreGraphics.CGSize(view.Bounds.Width * 0.55, view.Bounds.Height * 0.55);
        var format = new UIKit.UIGraphicsImageRendererFormat { Scale = 1 };
        using var renderer = new UIKit.UIGraphicsImageRenderer(size, format);
        using var image = renderer.CreateImage(_ => view.DrawViewHierarchy(new CoreGraphics.CGRect(CoreGraphics.CGPoint.Empty, size), true));
        var text = Convert.ToBase64String(image.AsJPEG(0.4f)!.ToArray());
        for (var i = 0; i * 900 < text.Length; i++)
        {
            ProbeLines.Add($"PIC {name} {i:000} {text.Substring(i * 900, Math.Min(900, text.Length - (i * 900)))}");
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
            // A page or tab opened from a sheet shows behind it, so the sheets go first.
            if (action is FrameAction.Push or FrameAction.SwitchTab)
            {
                await CloseSheetsAsync();
            }

            await (action switch
            {
                FrameAction.SwitchTab => SwitchTabAsync(path),
                FrameAction.Push => PushAsync(path),
                FrameAction.Present => PresentAsync(path),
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
        // A sheet's link back to the page it lies over: closing the sheet was all it takes.
        if (CurrentPage is FramePage current && current.WebView.Address.Path is { } shown
            && AppRoutes.Decide(shown, path) == FrameAction.Stay)
        {
            return;
        }

        var page = NewPage(TakeWebView(), path, isRoot: false, title: "");
        await Navigation.PushAsync(page);
        _pushed.Add(page);
    }

    private async Task PresentAsync(string path)
    {
        if (Handler?.MauiContext is not { } context)
        {
            return;
        }

        var webView = TakeWebView();
        webView.Address.Show(path);
        var sheet = new FrameSheet(webView, context, Colors.Background);
        sheet.Closed += () =>
        {
            _ = _sheets.Remove(sheet);
            webView.Release();
        };
        _sheets.Add(sheet);
        await sheet.PresentAsync();
        _ = Dispatcher.DispatchDelayed(SettleDelay, WarmUp);
    }

    /// <summary>Closes the sheets from the top one down.</summary>
    private async Task CloseSheetsAsync()
    {
        foreach (var sheet in _sheets.AsEnumerable().Reverse().ToList())
        {
            await sheet.CloseAsync();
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
