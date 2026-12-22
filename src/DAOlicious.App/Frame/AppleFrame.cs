#if IOS || MACCATALYST
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Controls.Platform.Compatibility;
using Microsoft.Maui.Platform;
using UIKit;
using WebKit;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// The few things MAUI's Shell does not offer on iOS and Mac Catalyst: bars in the system's own
/// material (Shell paints them opaque), large titles, and bars that follow the web view's scrolling.
/// </summary>
internal static class AppleFrame
{
    /// <summary>
    /// Ties a page's scroll view to the bars, so the large title collapses and the content fades
    /// under them.
    /// </summary>
    public static void LinkToBars(FramePage page)
    {
        if (page.WebView.Handler?.PlatformView is not WKWebView { ScrollView: { } scroll } || OnStack(page) is not { } controller)
        {
            return;
        }

        // MAUI turns the bounce off, which a large title needs to come back.
        scroll.Bounces = true;
        scroll.AlwaysBounceVertical = true;
        scroll.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Always;
        controller.SetContentScrollView(scroll, NSDirectionalRectEdge.Top | NSDirectionalRectEdge.Bottom);
        controller.NavigationItem.LargeTitleDisplayMode = page.IsRoot
            ? UINavigationItemLargeTitleDisplayMode.Always
            : UINavigationItemLargeTitleDisplayMode.Never;

        // The keyboard goes down with the finger, as in the system's own lists.
        scroll.KeyboardDismissMode = UIScrollViewKeyboardDismissMode.Interactive;
        if (page.IsRoot && scroll.RefreshControl is null)
        {
            scroll.RefreshControl = PullToRefresh(page.WebView.Address);
        }
    }

    /// <summary>
    /// Where a part of the current page's content is in the view that presents a popover. The page
    /// measures from below the bars, the web view itself reaches under them.
    /// </summary>
    /// <param name="inContent">The rectangle as the page measures it.</param>
    /// <returns>The same place in the presenting view.</returns>
    public static Rect OnScreen(Rect inContent)
    {
        if ((Shell.Current.CurrentPage as FramePage)?.WebView.Handler?.PlatformView is not WKWebView web
            || Platform.GetCurrentUIViewController()?.View is not { } target)
        {
            return inContent;
        }

        var inset = web.ScrollView.AdjustedContentInset;
        return web.ConvertRectToView(inContent.Offset(inset.Left, inset.Top).ToCGRect(), target).ToRectangle();
    }

    /// <summary>
    /// The system's own control instead of MAUI's <c>RefreshView</c>, which lays it over the content
    /// of a web view and does not know the large title.
    /// </summary>
    private static UIRefreshControl PullToRefresh(FrameAddress address)
    {
        var control = new UIRefreshControl();
        control.ValueChanged += async (sender, _) =>
        {
            try
            {
                await address.RefreshAsync();
            }
            finally
            {
                (sender as UIRefreshControl)?.EndRefreshing();
            }
        };
        return control;
    }

    /// <summary>A token's colour that follows light and dark.</summary>
    /// <param name="color">The token's two values.</param>
    public static UIColor Dynamic(FrameColor color)
    {
        var (light, dark) = (Color.FromArgb(color.Light).ToPlatform(), Color.FromArgb(color.Dark).ToPlatform());
        return UIColor.FromDynamicProvider(traits => traits.UserInterfaceStyle == UIUserInterfaceStyle.Dark ? dark : light);
    }

    /// <summary>
    /// Shows the page's next steps on the navigation controller's own toolbar at the bottom and hides
    /// it on a page without any.
    /// </summary>
    public static void ShowDock(FramePage page)
    {
        if (OnStack(page) is not { NavigationController: { } navigation } controller || navigation.TopViewController != controller)
        {
            return;
        }

        var address = page.WebView.Address;
        List<UIBarButtonItem> items = [];
        foreach (var item in address.Chrome?.Dock ?? [])
        {
            items.Add(new UIBarButtonItem(UIBarButtonSystemItem.FlexibleSpace));
            items.Add(new UIBarButtonItem(item.Label, UIBarButtonItemStyle.Plain, async (_, _) => await address.RunAsync(item))
            {
                AccessibilityLabel = item.Spoken ?? item.Label,
                AccessibilityIdentifier = item.Id,
            });
        }

        if (items.Count > 0)
        {
            items.Add(new UIBarButtonItem(UIBarButtonSystemItem.FlexibleSpace));
        }

        controller.SetToolbarItems([.. items], animated: false);
        navigation.SetToolbarHidden(items.Count == 0, animated: true);
    }

    /// <summary>
    /// Going back by a swipe anywhere on the page would take the swipe that turns a cooking step;
    /// the swipe from the edge stays.
    /// </summary>
    /// <param name="page">The page on top of its stack.</param>
    public static void ShareSwipes(FramePage page)
    {
        if ((OperatingSystem.IsIOSVersionAtLeast(26) || OperatingSystem.IsMacCatalystVersionAtLeast(26))
            && OnStack(page) is { NavigationController: { } navigation } controller && navigation.TopViewController == controller
            && navigation.InteractiveContentPopGestureRecognizer is { } swipe)
        {
            swipe.Enabled = page.WebView.Address.Chrome is not { Focus: true };
        }
    }

    /// <summary>The page's controller directly on its navigation stack: itself, or Shell's wrapper around it.</summary>
    private static UIViewController? OnStack(FramePage page)
    {
        var controller = (page.Handler as IPlatformViewHandler)?.ViewController;
        while (controller?.ParentViewController is { } parent and not UINavigationController)
        {
            controller = parent;
        }

        return controller;
    }
}

/// <summary>MAUI's Shell with the system's bars.</summary>
internal sealed class AppleShellRenderer : ShellRenderer
{
    /// <inheritdoc />
    protected override IShellNavBarAppearanceTracker CreateNavBarAppearanceTracker() => new SystemBars(((AppShell)Shell).Colors);

    /// <inheritdoc />
    protected override IShellTabBarAppearanceTracker CreateTabBarAppearanceTracker() => new SystemBars(((AppShell)Shell).Colors);
}

/// <summary>Leaves both bars in the system's material and only tints them.</summary>
/// <param name="colors">The frame's colours.</param>
internal sealed class SystemBars(FrameColors colors) : IShellNavBarAppearanceTracker, IShellTabBarAppearanceTracker
{
    private readonly UIColor _accent = AppleFrame.Dynamic(colors.Accent);

    /// <inheritdoc />
    public void SetAppearance(UINavigationController controller, ShellAppearance appearance) => ResetAppearance(controller);

    /// <inheritdoc />
    public void ResetAppearance(UINavigationController controller)
    {
        var bar = controller.NavigationBar;
        bar.Translucent = true;
        bar.PrefersLargeTitles = true;
        bar.TintColor = _accent;
        controller.Toolbar.TintColor = _accent;
    }

    /// <inheritdoc />
    public void SetAppearance(UITabBarController controller, ShellAppearance appearance) => ResetAppearance(controller);

    /// <inheritdoc />
    public void ResetAppearance(UITabBarController controller) => controller.TabBar.TintColor = _accent;

    /// <inheritdoc />
    public void SetHasShadow(UINavigationController controller, bool hasShadow)
    {
    }

    /// <inheritdoc />
    public void UpdateLayout(UINavigationController controller)
    {
    }

    /// <inheritdoc />
    public void UpdateLayout(UITabBarController controller)
    {
    }

    /// <inheritdoc />
    public void Dispose() => _accent.Dispose();
}
#endif
