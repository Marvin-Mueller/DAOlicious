#if ANDROID
using Android.Content.Res;
using AndroidX.Core.View;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using DAOlicious.Web.Navigation;
using MauiToolbar = Microsoft.Maui.Controls.Toolbar;

namespace DAOlicious.App.Frame;

/// <summary>
/// What MAUI leaves out when it paints Android's bars. The bars' own colours come from
/// <see cref="AppShell"/>; <c>MauiAndroidSystemBarsUseMauiChrome</c> in the project file carries
/// them on behind the system's clock and buttons.
/// </summary>
internal static class AndroidBars
{
    /// <summary>MAUI draws a toolbar item's picture as it is, black; here it follows the bar's colour.</summary>
    public static void TintToolbarIcons()
    {
        ToolbarHandler.Mapper.AppendToMapping<MauiToolbar, IToolbarHandler>(nameof(MauiToolbar.ToolbarItems), Tint);
        ToolbarHandler.Mapper.AppendToMapping<MauiToolbar, IToolbarHandler>(nameof(MauiToolbar.IconColor), Tint);
    }

    /// <summary>The app shows its dark theme now.</summary>
    public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    /// <summary>Whether the system shows its dark theme, known before the app has started.</summary>
    /// <param name="configuration">The activity's.</param>
    public static bool IsNight(Configuration? configuration) =>
        ((int)(configuration?.UiMode ?? UiMode.NightNo) & (int)UiMode.NightMask) == (int)UiMode.NightYes;

    /// <summary>Dark clock and system buttons on light bars, light ones on dark bars.</summary>
    /// <param name="window">The app's window or a sheet's.</param>
    /// <param name="dark">The bars are dark.</param>
    public static void MatchSystemIcons(Android.Views.Window? window, bool dark)
    {
        if (window is null || WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars)
        {
            return;
        }

        bars.AppearanceLightStatusBars = !dark;
        bars.AppearanceLightNavigationBars = !dark;
    }

    /// <summary>
    /// The strip behind the system buttons. MAUI paints it only together with the tab bar, so on a
    /// page without one it would keep the old theme's colour. From Android 15 on this counts only for
    /// three-button navigation; with gestures the page itself lies there.
    /// </summary>
    /// <param name="window">The app's window.</param>
    /// <param name="color">Both themes' colours.</param>
    /// <param name="dark">The bars are dark.</param>
    public static void PaintNavigationBar(Android.Views.Window? window, FrameColor color, bool dark)
    {
#pragma warning disable CA1422 // Deprecated since Android 15, but there is no other way to colour the three-button strip.
        window?.SetNavigationBarColor(In(color, dark));
#pragma warning restore CA1422
    }

    /// <summary>The colour for the theme the app shows now.</summary>
    /// <param name="color">Both themes' colours.</param>
    public static Android.Graphics.Color Now(FrameColor color) => In(color, IsDark);

    private static Android.Graphics.Color In(FrameColor color, bool dark) =>
        Color.FromArgb(dark ? color.Dark : color.Light).ToPlatform();

    private static void Tint(IToolbarHandler handler, MauiToolbar toolbar)
    {
        if (toolbar.IconColor is not { } color || handler.PlatformView?.Menu is not { } menu)
        {
            return;
        }

        var tint = ColorStateList.ValueOf(color.ToPlatform());
        for (var i = 0; i < menu.Size(); i++)
        {
            _ = menu.GetItem(i)?.SetIconTintList(tint);
        }
    }
}
#endif
