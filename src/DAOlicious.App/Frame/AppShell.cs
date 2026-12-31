using DAOlicious.App.Accounts;
using DAOlicious.App.Core;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Navigation;
using DAOlicious.Web.Recipes;

namespace DAOlicious.App.Frame;

/// <summary>
/// The app's native frame (ADR 0088): the four tabs with a navigation stack each. It carries out
/// what <see cref="AppRoutes"/> decides for a tapped link.
/// </summary>
public sealed class AppShell : Shell
{
    /// <summary>Long enough for a page transition to end before web views are started or thrown away.</summary>
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(600);

    private readonly DevicePhotos _photos;
    private readonly Color _paperLight;
    private readonly Color _paperDark;
    private readonly List<FramePage> _pushed = [];
    private readonly List<FrameSheet> _sheets = [];
    private bool _opening;

    /// <summary>Creates the tabs.</summary>
    /// <param name="texts">Tab names in the device's language.</param>
    /// <param name="colors">The frame's colours, from the web app's tokens.</param>
    /// <param name="photos">The recipe pictures its web views show.</param>
    public AppShell(Texts texts, FrameColors colors, DevicePhotos photos)
    {
        Colors = colors;
        _photos = photos;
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
#if APP_SCREENS
        Loaded += async (_, _) =>
        {
            foreach (var path in LaunchPaths.Read())
            {
                await Task.Delay(SettleDelay);
#if IOS
                if (Widgets.WidgetPictures.Show(path))
                {
                    continue;
                }
#endif
                await OpenAsync(AppRoutes.Decide(RecipeListView.Page, path), path);
            }
        };
#endif
    }

    /// <summary>The frame's colours.</summary>
    public FrameColors Colors { get; }

    /// <summary>A started web view without a page, taken by the next push.</summary>
    private FrameWebView? Spare { get; set; }

    /// <summary>Opens a page that was asked for outside the content, e.g. by a tapped notification.</summary>
    /// <param name="path">The page's path.</param>
    public Task OpenLinkAsync(string path) =>
        OpenAsync(AppRoutes.Decide((CurrentPage as FramePage)?.WebView.Address.Path ?? RecipeListView.Page, path), path);

    private async Task OpenAsync(FrameAction action, string path)
    {
        // A second tap while the first one's page is still arriving.
        if (_opening)
        {
            return;
        }

        _opening = true;
        var fromSheet = _sheets.Count > 0;
        try
        {
            // A page or tab opened from a sheet shows behind it, so the sheets go first.
            if (action is FrameAction.Push or FrameAction.SwitchTab or FrameAction.Stay)
            {
                await CloseSheetsAsync();
            }

            await (action switch
            {
                FrameAction.SwitchTab => SwitchTabAsync(path, fromSheet),
                FrameAction.Push => PushAsync(path),
                FrameAction.Present => PresentAsync(path),
                FrameAction.OpenBrowser => Browser.Default.OpenAsync(new Uri(SignInSetup.Server, path), BrowserLaunchMode.SystemPreferred),
                FrameAction.Stay => FollowAsync(CurrentPage, path),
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
            await FollowAsync(current, path);
            return;
        }

        // "Done" in cooking mode leads to the recipe it was opened from: back to it, not a second one on top.
        if (Navigation.NavigationStack is [.., FramePage below, _] && below.WebView.Address.Path is { } previous
            && AppRoutes.Decide(previous, path) == FrameAction.Stay)
        {
            _ = await Navigation.PopAsync();
            await FollowAsync(below, path);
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
        var sheet = new FrameSheet(webView, context, Colors);
        sheet.Closed += Drop;
        _sheets.Add(sheet);
        if (!await sheet.PresentAsync())
        {
            Drop();
        }

        _ = Dispatcher.DispatchDelayed(SettleDelay, WarmUp);

        void Drop()
        {
            _ = _sheets.Remove(sheet);

            // A link that closed the sheet is still being answered inside its web view.
            _ = Dispatcher.DispatchDelayed(SettleDelay, webView.Release);
        }
    }

    /// <summary>Closes the sheets from the top one down.</summary>
    private async Task CloseSheetsAsync()
    {
        foreach (var sheet in _sheets.AsEnumerable().Reverse().ToList())
        {
            await sheet.CloseAsync();
        }
    }

    /// <summary>Shows a tab. A link in a sheet says exactly what the page below shows, also when it takes every filter away.</summary>
    /// <param name="path">The address in the tab.</param>
    /// <param name="fromSheet">The link was tapped in a sheet.</param>
    private async Task SwitchTabAsync(string path, bool fromSheet)
    {
        await GoToAsync($"//{RouteName(AppRoutes.PathOnly(path))}");
        if (fromSheet && CurrentPage is FramePage below)
        {
            below.WebView.Address.Show(path);
            return;
        }

        await FollowAsync(CurrentPage, path);
    }

    /// <summary>Lets a page that is already open show the place a link names on it.</summary>
    /// <param name="page">The open page.</param>
    /// <param name="path">The link's path.</param>
    private static Task FollowAsync(Page? page, string path)
    {
        if (page is FramePage open && AppRoutes.NamesAPlace(path))
        {
            open.WebView.Address.Show(path);
        }

        return Task.CompletedTask;
    }

    private FramePage NewPage(FrameWebView webView, string path, bool isRoot, string title)
    {
        webView.Address.Show(path);
        var page = new FramePage(webView, isRoot, Colors) { Title = title };
        // Shell has a property of the same name, the bar's colour.
        page.SetAppThemeColor(VisualElement.BackgroundColorProperty, _paperLight, _paperDark);
        page.NavigatedTo += (_, _) => Dispatcher.DispatchDelayed(SettleDelay, () =>
        {
            ReleasePopped();
            WarmUp();
        });
        return page;
    }

    private FrameWebView NewWebView() => new(new FrameAddress(OpenAsync), _photos);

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

    private static string RouteName(string path) => path.Trim('/');

#if ANDROID
    private void Paint(BindableProperty property, FrameColor color) =>
        this.SetAppThemeColor(property, Color.FromArgb(color.Light), Color.FromArgb(color.Dark));
#endif
}
