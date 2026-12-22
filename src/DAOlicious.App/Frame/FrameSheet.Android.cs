#if ANDROID
using Android.Views;
using Android.Widget;
using AndroidX.Core.Widget;
using Google.Android.Material.BottomSheet;
using Microsoft.Maui.Platform;
using DAOlicious.Web.Navigation;

namespace DAOlicious.App.Frame;

/// <summary>
/// One sheet route as a Material bottom sheet with a drag handle: half height first, full when
/// pulled up. It has its own web view (ADR 0088, point 5), so the page underneath stays as it was.
/// </summary>
public sealed class FrameSheet
{
    private readonly BottomSheetDialog _dialog;

    /// <summary>Prepares the sheet.</summary>
    /// <param name="webView">The content, its address already set.</param>
    /// <param name="context">The window's context.</param>
    /// <param name="paper">The sheet's own surface.</param>
    public FrameSheet(FrameWebView webView, IMauiContext context, FrameColor paper)
    {
        var android = context.Context ?? throw new InvalidOperationException("The window has no Android context.");
        var dark = Application.Current?.RequestedTheme == AppTheme.Dark;

        // A web view does not pass its scrolling on to the sheet; at its full height inside a
        // nested scroll view it does, so a pull at the top closes and anywhere else scrolls.
        var scroll = new NestedScrollView(android) { FillViewport = true };
        scroll.AddView(webView.ToPlatform(context), Size(ViewGroup.LayoutParams.WrapContent));
        var column = new LinearLayout(android) { Orientation = Orientation.Vertical };
        column.SetBackgroundColor(Color.FromArgb(dark ? paper.Dark : paper.Light).ToPlatform());
        column.AddView(new BottomSheetDragHandleView(android), Size(ViewGroup.LayoutParams.WrapContent));
        column.AddView(scroll, Size(ViewGroup.LayoutParams.MatchParent));

        _dialog = new BottomSheetDialog(android);
        _dialog.SetContentView(column, Size(ViewGroup.LayoutParams.MatchParent));
        _dialog.Behavior.FitToContents = false;
        _dialog.Behavior.SkipCollapsed = true;
        _dialog.Behavior.State = BottomSheetBehavior.StateHalfExpanded;
        _dialog.DismissEvent += (_, _) => Closed?.Invoke();
    }

    /// <summary>Raised once the sheet is gone, whoever closed it.</summary>
    public event Action? Closed;

    /// <summary>Slides the sheet in over the current page or sheet.</summary>
    public Task PresentAsync()
    {
        _dialog.Show();
        return Task.CompletedTask;
    }

    /// <summary>Slides the sheet out.</summary>
    public Task CloseAsync()
    {
        _dialog.Dismiss();
        return Task.CompletedTask;
    }

    private static ViewGroup.LayoutParams Size(int height) => new(ViewGroup.LayoutParams.MatchParent, height);
}
#endif
