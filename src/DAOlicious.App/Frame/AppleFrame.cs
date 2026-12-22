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
    /// under them. The navigation bar looks at the controller directly on its stack, which for a
    /// tab's first page is Shell's wrapper around it.
    /// </summary>
    public static void LinkToBars(FramePage page)
    {
        if (page.WebView.Handler?.PlatformView is not WKWebView { ScrollView: { } scroll }
            || (page.Handler as IPlatformViewHandler)?.ViewController is not { } controller)
        {
            return;
        }

        while (controller.ParentViewController is { } parent and not UINavigationController)
        {
            controller = parent;
        }

        // MAUI turns the bounce off, which a large title needs to come back.
        scroll.Bounces = true;
        scroll.AlwaysBounceVertical = true;
        scroll.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Always;
        controller.SetContentScrollView(scroll, NSDirectionalRectEdge.Top | NSDirectionalRectEdge.Bottom);
        controller.NavigationItem.LargeTitleDisplayMode = page.IsRoot
            ? UINavigationItemLargeTitleDisplayMode.Always
            : UINavigationItemLargeTitleDisplayMode.Never;
    }

    /// <summary>A token's colour that follows light and dark.</summary>
    /// <param name="color">The token's two values.</param>
    public static UIColor Dynamic(FrameColor color)
    {
        var (light, dark) = (Color.FromArgb(color.Light).ToPlatform(), Color.FromArgb(color.Dark).ToPlatform());
        return UIColor.FromDynamicProvider(traits => traits.UserInterfaceStyle == UIUserInterfaceStyle.Dark ? dark : light);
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
