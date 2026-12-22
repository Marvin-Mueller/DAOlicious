#if IOS || MACCATALYST
using Microsoft.Maui.Platform;
using UIKit;
using WebKit;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// One sheet route as the system's own sheet: half or full height with a grabber on the iPhone, a
/// card on the iPad and the Mac. It has its own web view (ADR 0088, point 5), so the page
/// underneath stays as it was.
/// </summary>
public sealed class FrameSheet
{
    /// <summary>Longer than the system takes to slide a sheet out.</summary>
    private static readonly TimeSpan DismissLimit = TimeSpan.FromSeconds(1);

    private readonly UINavigationController _controller;
    private readonly TaskCompletionSource _gone = new();

    /// <summary>Prepares the sheet.</summary>
    /// <param name="webView">The content, its address already set.</param>
    /// <param name="context">The window's context.</param>
    /// <param name="colors">The frame's colours; the background shows until the content has rendered.</param>
    public FrameSheet(FrameWebView webView, IMauiContext context, FrameColors colors)
    {
        // The navigation bar only carries the system's close button: the Mac has no swipe down.
        var content = new SheetContent(webView.ToPlatform(context), AppleFrame.Dynamic(colors.Background), OnGone);
        _controller = new UINavigationController(content) { ModalPresentationStyle = UIModalPresentationStyle.PageSheet };
        if (_controller.SheetPresentationController is { } sheet)
        {
            sheet.Detents = [UISheetPresentationControllerDetent.CreateMediumDetent(), UISheetPresentationControllerDetent.CreateLargeDetent()];
            sheet.PrefersGrabberVisible = true;
        }
    }

    /// <summary>Raised once the sheet is gone, whoever closed it.</summary>
    public event Action? Closed;

    /// <summary>Slides the sheet in over the current page or sheet.</summary>
    /// <returns>False when it could not be shown; <see cref="Closed"/> is then never raised.</returns>
    public async Task<bool> PresentAsync()
    {
        // The system refuses to present over a sheet that is sliding out, and then may never call
        // back. Its links are leaving with it, so the tap does nothing.
        if (Platform.GetCurrentUIViewController() is not { IsBeingDismissed: false } top)
        {
            return false;
        }

        var shown = top.PresentViewControllerAsync(_controller, animated: true);
        if (_controller.PresentingViewController is null)
        {
            return false;
        }

        await shown;
        return true;
    }

    /// <summary>Slides the sheet out.</summary>
    public Task CloseAsync() => _controller switch
    {
        // Already on its way out by hand: a second dismissal may never call back.
        { IsBeingDismissed: true } => Task.WhenAny(_gone.Task, Task.Delay(DismissLimit)),
        { PresentingViewController: { } below } => below.DismissViewControllerAsync(animated: true),
        _ => Task.CompletedTask,
    };

    private void OnGone()
    {
        _ = _gone.TrySetResult();
        Closed?.Invoke();
    }

    /// <summary>The web view, edge to edge under the bar.</summary>
    /// <param name="web">The web view's native side.</param>
    /// <param name="paper">Shows until it has rendered.</param>
    /// <param name="closed">Called once the sheet is gone.</param>
    private sealed class SheetContent(UIView web, UIColor paper, Action closed) : UIViewController
    {
        /// <inheritdoc />
        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            View!.BackgroundColor = paper;
            if (web is WKWebView { ScrollView: { } scroll })
            {
                scroll.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Always;
            }

            web.TranslatesAutoresizingMaskIntoConstraints = false;
            View.AddSubview(web);
            NSLayoutConstraint.ActivateConstraints(
            [
                web.TopAnchor.ConstraintEqualTo(View.TopAnchor),
                web.BottomAnchor.ConstraintEqualTo(View.BottomAnchor),
                web.LeadingAnchor.ConstraintEqualTo(View.LeadingAnchor),
                web.TrailingAnchor.ConstraintEqualTo(View.TrailingAnchor),
            ]);
            NavigationItem.RightBarButtonItem = new UIBarButtonItem(UIBarButtonSystemItem.Close, (_, _) => DismissViewController(true, null));
        }

        /// <inheritdoc />
        public override void ViewDidDisappear(bool animated)
        {
            base.ViewDidDisappear(animated);

            // Also called when another sheet or the browser covers this one.
            if (NavigationController?.IsBeingDismissed == true)
            {
                // The button holds this controller; without it both can be collected.
                NavigationItem.RightBarButtonItem = null;
                closed();
            }
        }
    }
}
#endif
