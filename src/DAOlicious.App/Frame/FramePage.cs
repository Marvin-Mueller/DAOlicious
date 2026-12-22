namespace DAOlicious.App.Frame;

/// <summary>One native page: a web view under the system's bars.</summary>
public sealed class FramePage : ContentPage
{
    /// <summary>Creates the page.</summary>
    /// <param name="webView">The content.</param>
    /// <param name="isRoot">True for a tab's first page, which has the large title.</param>
    public FramePage(FrameWebView webView, bool isRoot)
    {
        WebView = webView;
        IsRoot = isRoot;
#if ANDROID
        Content = isRoot ? PullToRefresh(webView) : webView;
#else
        Content = webView;
#endif
#if IOS || MACCATALYST
        // The content scrolls under the bars; the scroll view keeps the insets itself.
        SafeAreaEdges = SafeAreaEdges.None;
        NavigatedTo += (_, _) => AppleFrame.LinkToBars(this);
#endif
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
}
