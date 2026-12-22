#if ANDROID
using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using AndroidX.Core.Widget;
using Google.Android.Material.BottomSheet;
using Google.Android.Material.Shape;
using Microsoft.Maui.Platform;
using DAOlicious.Web.Navigation;
using ColorStateList = Android.Content.Res.ColorStateList;

namespace DAOlicious.App.Frame;

/// <summary>
/// One sheet route as a Material bottom sheet with a drag handle: half height first, full when
/// pulled up. It has its own web view (ADR 0088, point 5), so the page underneath stays as it was.
/// </summary>
public sealed class FrameSheet
{
    private readonly BottomSheetDialog _dialog;
    private readonly BottomSheetDragHandleView _handle;
    private readonly Android.Views.View? _frame;
    private readonly FrameColors _colors;

    /// <summary>Prepares the sheet.</summary>
    /// <param name="webView">The content, its address already set.</param>
    /// <param name="context">The window's context.</param>
    /// <param name="colors">The frame's colours.</param>
    public FrameSheet(FrameWebView webView, IMauiContext context, FrameColors colors)
    {
        var android = context.Context ?? throw new InvalidOperationException("The window has no Android context.");
        _colors = colors;

        // The activity's theme is not a Material 3 one and lacks the colours the drag handle reads,
        // so the dialog brings its own theme and the handle is built from it.
        _dialog = new BottomSheetDialog(android, Resource.Style.FrameSheetDialog);

        // A web view does not pass its scrolling on to the sheet; at its full height inside a
        // nested scroll view it does, so a pull at the top closes and anywhere else scrolls.
        var scroll = new NestedScrollView(android) { FillViewport = true };
        scroll.AddView(webView.ToPlatform(context), Size(ViewGroup.LayoutParams.WrapContent));
        var column = new LinearLayout(android) { Orientation = Orientation.Vertical };
        _handle = new BottomSheetDragHandleView(_dialog.Context);
        column.AddView(_handle, Size(ViewGroup.LayoutParams.WrapContent));
        column.AddView(scroll, Size(ViewGroup.LayoutParams.MatchParent));

        _dialog.SetContentView(column, Size(ViewGroup.LayoutParams.MatchParent));

        // Material's own container wraps its content, and a short sheet would float above the edge.
        if (column.Parent is Android.Views.View { LayoutParameters: { } container } frame)
        {
            container.Height = ViewGroup.LayoutParams.MatchParent;
            frame.LayoutParameters = container;
            _frame = frame;
        }

        Paint();

        _dialog.Behavior.FitToContents = false;
        _dialog.Behavior.SkipCollapsed = true;
        _dialog.Behavior.State = BottomSheetBehavior.StateHalfExpanded;
        _dialog.DismissEvent += (_, _) => Closed?.Invoke();

        // Material gives the frame its background only at the first layout, just before this event.
        _dialog.ShowEvent += (_, _) => Paint();

        // Not until the dismissal: Android can end the activity under an open sheet, which then
        // leaves the screen without being dismissed.
        _handle.ViewAttachedToWindow += (_, _) => FollowTheme(true);
        _handle.ViewDetachedFromWindow += (_, _) => FollowTheme(false);
    }

    /// <summary>Raised once the sheet is gone, whoever closed it.</summary>
    public event Action? Closed;

    /// <summary>Slides the sheet in over the current page or sheet.</summary>
    /// <returns>False when it could not be shown; <see cref="Closed"/> is then never raised.</returns>
    public Task<bool> PresentAsync()
    {
        _dialog.Show();
        return Task.FromResult(true);
    }

    /// <summary>Slides the sheet out.</summary>
    public Task CloseAsync()
    {
        _dialog.Dismiss();
        return Task.CompletedTask;
    }

    private void FollowTheme(bool follow)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        app.RequestedThemeChanged -= OnThemeChanged;
        if (follow)
        {
            app.RequestedThemeChanged += OnThemeChanged;
        }
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => Paint();

    /// <summary>The dialog keeps the theme it was made with, so its colours are set by hand.</summary>
    private void Paint()
    {
        // A sheet is a window of its own, with its own clock and system buttons.
        AndroidBars.MatchSystemIcons(_dialog.Window, AndroidBars.IsDark);
        _handle.ImageTintList = ColorStateList.ValueOf(AndroidBars.Now(_colors.TextQuiet));

        // A tint keeps Material's own rounded corners; the system's strip below is part of the frame.
        var background = ColorStateList.ValueOf(AndroidBars.Now(_colors.Background));
        _frame?.BackgroundTintList = background;

        // Once the sheet reaches the top, Material picks the clock's colour from the fill, not from
        // the tint, and reads it only when the insets arrive.
        if (_frame?.Background is MaterialShapeDrawable shape)
        {
            shape.FillColor = background;
            ViewCompat.RequestApplyInsets(_frame);
        }
    }

    private static ViewGroup.LayoutParams Size(int height) => new(ViewGroup.LayoutParams.MatchParent, height);
}
#endif
