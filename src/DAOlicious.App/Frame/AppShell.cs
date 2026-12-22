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
    }

#if IOS
    /// <summary>Temporary probe, removed before review.</summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!_probing)
        {
            _probing = true;
            _ = ProbeAsync();
        }
    }

    private bool _probing;

    private async Task ProbeAsync()
    {
        var log = new List<string>();
        async Task<string> Js(string code)
        {
            try
            {
                var web = ((CurrentPage as FramePage)?.WebView.Handler?.PlatformView as WebKit.WKWebView)!;
                return (await web.EvaluateJavaScriptAsync(code))?.ToString() ?? "null";
            }
            catch (Exception e)
            {
                return e.GetType().Name + " " + e.Message;
            }
        }

        const string rects = "(()=>{const r=s=>{const e=[...document.querySelectorAll(s)].find(x=>x.getClientRects().length);if(!e)return s+' none';const b=e.getBoundingClientRect();return s+' '+Math.round(b.top)+'-'+Math.round(b.bottom)};return [innerHeight,scrollY,visualViewport.offsetTop,r('.cook__top'),r('.cook-step__nav'),r('.cook-step__label'),document.visibilityState,typeof AudioContext,'wakeLock' in navigator,localStorage['dao-cook-timers']||''].join(' | ')})()";
        void Shot(string name)
        {
            var window = UIKit.UIApplication.SharedApplication.ConnectedScenes.OfType<UIKit.UIWindowScene>().SelectMany(x => x.Windows).First(w => w.IsKeyWindow);
            var size = new CoreGraphics.CGSize(window.Bounds.Width * 0.6, window.Bounds.Height * 0.6);
            var image = new UIKit.UIGraphicsImageRenderer(size, new UIKit.UIGraphicsImageRendererFormat { Scale = 1 })
                .CreateImage(_ => window.DrawViewHierarchy(new CoreGraphics.CGRect(CoreGraphics.CGPoint.Empty, size), true));
            var text = Convert.ToBase64String(image.AsJPEG(0.4f)!.ToArray());
            for (var i = 0; (i * 900) < text.Length; i++)
            {
                log.Add($"PIC {name} {i:00} {text.Substring(i * 900, Math.Min(900, text.Length - (i * 900)))}");
            }
        }

        try
        {
            await Task.Delay(9000);
            await OpenAsync(FrameAction.Push, "/recipe/demo-3");
            await Task.Delay(3500);
            await OpenAsync(FrameAction.Push, "/recipe/demo-3/cook");
            await Task.Delay(3500);
            var page = (FramePage)CurrentPage;
            log.Add($"PROBE cook screenOn={DeviceDisplay.Current.KeepScreenOn} chrome={page.WebView.Address.Chrome} stack={Navigation.NavigationStack.Count}");
            log.Add("PROBE rects " + await Js(rects));
            _ = await Js("document.querySelector('.cook-step.is-current [data-cook-go]').click()");
            await Task.Delay(500);
            log.Add("PROBE step1 " + await Js(rects));
            _ = await Js("document.querySelector('.cook-step.is-current .timer-chip').click();document.querySelector('[data-hero-start]').click();document.querySelector('[data-hero-close]').click()");
            await Task.Delay(1200);
            Shot("cook");
            await page.WebView.Address.RunAsync(page.WebView.Address.Chrome!.Actions[0]);
            await Task.Delay(600);
            log.Add("PROBE hero " + await Js("String(document.querySelector('[data-timer-hero]').open)"));
            Shot("hero");
            await OpenAsync(FrameAction.Push, "/recipe/demo-3");
            await Task.Delay(2500);
            log.Add($"PROBE back screenOn={DeviceDisplay.Current.KeepScreenOn} stack={Navigation.NavigationStack.Count} " + await Js("[location.href,document.querySelector('.recipe__timers').innerText,document.visibilityState,localStorage['dao-cook-timers']].join(' | ')"));
        }
        catch (Exception e)
        {
            log.Add("PROBE failed " + e);
        }

        foreach (var line in log)
        {
            Console.Error.WriteLine(line);
        }

        Environment.Exit(0);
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

        // "Done" in cooking mode leads to the recipe it was opened from: back to it, not a second one on top.
        if (Navigation.NavigationStack is [.., FramePage below, _] && below.WebView.Address.Path is { } previous
            && AppRoutes.Decide(previous, path) == FrameAction.Stay)
        {
            _ = await Navigation.PopAsync();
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
