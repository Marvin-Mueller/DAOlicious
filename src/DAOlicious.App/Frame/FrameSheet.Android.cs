#if ANDROID
using Android.Content.Res;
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
        _dialog.DismissEvent += (_, _) => OnGone();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged += OnThemeChanged;
        }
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

    private void OnGone()
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
        }

        Closed?.Invoke();
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => Paint();

    /// <summary>The dialog keeps the theme it was made with, so its colours are set by hand.</summary>
    private void Paint()
    {
        _handle.ImageTintList = ColorStateList.ValueOf(AndroidBars.Now(_colors.TextQuiet));

        // A tint keeps Material's own rounded corners; the system's strip below is part of the frame.
        if (_frame is not null)
        {
            _frame.BackgroundTintList = ColorStateList.ValueOf(AndroidBars.Now(_colors.Background));
        }
    }

    private static ViewGroup.LayoutParams Size(int height) => new(ViewGroup.LayoutParams.MatchParent, height);
}
#endif
