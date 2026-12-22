using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>One native page: a web view under the system's bars, which show the page's chrome.</summary>
public sealed class FramePage : ContentPage
{
#if ANDROID
    private readonly FrameDock _dock;
#endif

    /// <summary>Creates the page.</summary>
    /// <param name="webView">The content.</param>
    /// <param name="isRoot">True for a tab's first page, which has the large title.</param>
    /// <param name="colors">The frame's colours.</param>
    public FramePage(FrameWebView webView, bool isRoot, FrameColors colors)
    {
        ArgumentNullException.ThrowIfNull(webView);
        WebView = webView;
        IsRoot = isRoot;
#if ANDROID
        View content = isRoot ? PullToRefresh(webView) : webView;
        _dock = new FrameDock(colors, webView.Address);
        Grid.SetRow(_dock, 1);
        Content = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
            Children = { content, _dock },
        };
#else
        _ = colors;
        Content = webView;
#endif
#if IOS || MACCATALYST
        // The content scrolls under the bars; the scroll view keeps the insets itself.
        SafeAreaEdges = SafeAreaEdges.None;
        NavigatedTo += (_, _) =>
        {
            AppleFrame.LinkToBars(this);
            AppleFrame.ShowDock(this);
        };
#endif
        webView.Address.ChromeChanged += () => Dispatcher.Dispatch(ShowChrome);
    }

#if ANDROID
    private static RefreshView PullToRefresh(FrameWebView webView)
    {
        var view = new RefreshView { Content = webView };
        view.Refreshing += async (_, _) =>
        {
            try
            {
                await webView.Address.RefreshAsync();
            }
            finally
            {
                view.IsRefreshing = false;
            }
        };
        return view;
    }
#endif

    /// <summary>The content.</summary>
    public FrameWebView WebView { get; }

    /// <summary>True for a tab's first page.</summary>
    public bool IsRoot { get; }

    private void ShowChrome()
    {
        if (WebView.Address.Chrome is not { } chrome)
        {
            return;
        }

        Title = chrome.Title;
        ToolbarItems.Clear();
        foreach (var item in chrome.Actions)
        {
            ToolbarItems.Add(ToolbarItemFor(item, ToolbarItemOrder.Primary));
        }

        foreach (var item in chrome.Menu)
        {
            ToolbarItems.Add(ToolbarItemFor(item, ToolbarItemOrder.Secondary));
        }

        // The dock takes the tab bar's place, as on the web.
        Shell.SetTabBarIsVisible(this, chrome.Dock.Count == 0);
#if ANDROID
        _dock.Show(chrome.Dock);
#elif IOS || MACCATALYST
        AppleFrame.ShowDock(this);
#endif
    }

    private ToolbarItem ToolbarItemFor(ChromeItem item, ToolbarItemOrder order)
    {
        var button = new ToolbarItem
        {
            Text = item.Label,
            IconImageSource = $"bar_{item.Icon}.png",
            Order = order,
            AutomationId = item.Id,
        };
        SemanticProperties.SetDescription(button, item.Spoken ?? item.Label);
        button.Clicked += async (_, _) => await WebView.Address.RunAsync(item);
        return button;
    }
}
