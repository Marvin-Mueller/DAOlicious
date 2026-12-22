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
        Content = webView;
#if IOS || MACCATALYST
        // The content scrolls under the bars; the scroll view keeps the insets itself.
        SafeAreaEdges = SafeAreaEdges.None;
        NavigatedTo += (_, _) => AppleFrame.LinkToBars(this);
#endif
    }

    /// <summary>The content.</summary>
    public FrameWebView WebView { get; }

    /// <summary>True for a tab's first page.</summary>
    public bool IsRoot { get; }
}
